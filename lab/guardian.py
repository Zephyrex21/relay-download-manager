"""Seeded process interruptions after committed blocks on a disposable download."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import random
import tempfile
from threading import Barrier

from fixture import serve
from large_resume import transfer


def check(worker, root, source, stop, damage, connections, size, piece_size, coalesced):
    base, digest, requests = source
    url = base + "/range"
    output = root / "hyperion.bin"
    transfer(worker, root, url, digest, False, crash_after=stop, connections=connections)
    meta = json.loads((root / "hyperion.bin.partial.json").read_bytes())
    saved = {int(key) for key in meta["Pieces"]}
    count = size // piece_size
    if (output.exists() or len(saved) != stop or meta["PieceSize"] != piece_size
            or not saved.issubset(range(count)) or (connections == 1 and saved != set(range(stop)))):
        raise RuntimeError(f"unexpected state after checkpoint {stop}: {saved}")
    if damage is not None:
        damage = sorted(saved)[damage // piece_size] * piece_size + damage % piece_size
        with (root / "hyperion.bin.partial").open("r+b") as data:
            data.seek(damage)
            changed = data.read(1)[0] ^ 1
            data.seek(damage)
            data.write(bytes([changed]))
        saved.remove(damage // piece_size)
    requests.clear()
    transfer(worker, root, url, digest, False, connections=connections)
    actual = sorted(r for _, r in requests if r != "bytes=0-0")
    missing = sorted(set(range(count)) - saved)
    if coalesced:
        received = []
        for interval in actual:
            first, last = map(int, interval.removeprefix("bytes=").split("-"))
            if first % piece_size or (last + 1) % piece_size or not 0 <= first <= last < size:
                raise ValueError(f"invalid range boundaries: {interval}")
            received.extend(range(first // piece_size, last // piece_size + 1))
        if sorted(received) != missing:
            raise RuntimeError(f"expected missing pieces {missing}, got {received}")
    else:
        expected = sorted(f"bytes={i*piece_size}-{(i+1)*piece_size-1}" for i in missing)
        if actual != expected:
            raise RuntimeError(f"expected {expected}, got {actual}")
    with output.open("rb") as data:
        if hashlib.file_digest(data, "sha256").hexdigest() != digest:
            raise ValueError("resumed digest mismatch")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("worker", type=Path)
    parser.add_argument("--seed", type=int, default=9007)
    parser.add_argument("--trials", type=int, default=12)
    parser.add_argument("--workers", type=int, choices=range(1, 9), default=1)
    parser.add_argument("--connections", type=int, choices=(1, 4), default=1)
    parser.add_argument("--coalesced", action="store_true", help="Exercise multi-piece requests at 64 MiB")
    args = parser.parse_args()
    if args.trials < 1:
        parser.error("trials must be positive")
    mib, piece_mib = (64, 4) if args.coalesced else (8, 1)
    piece_size = piece_mib * 1048576
    size = mib * 1048576
    group = min(8, size // piece_size // (2 * args.connections)) if args.coalesced else 1
    rng = random.Random(args.seed)
    cases = []
    for trial in range(args.trials):
        stop = rng.randint(1, 7)
        damage = rng.randrange(stop * piece_size) if trial % 2 else None
        cases.append((trial + 1, stop, damage))

    def batch(items):
        # Each lane owns a server and request log. Trial inputs are independent of scheduling.
        gate = Barrier(args.connections, timeout=15)
        first_wave = set()
        span = group * piece_size
        initial_ranges = {f"bytes={i*span}-{(i+1)*span-1}" for i in range(args.connections)}

        def synchronize(path, interval):
            if path == "/range" and interval in first_wave:
                first_wave.remove(interval)
                gate.wait()

        with serve(mib, before_response=synchronize) as source:
            for index, stop, damage in items:
                first_wave.update(initial_ranges)
                with tempfile.TemporaryDirectory() as tmp:
                    try:
                        check(args.worker.resolve(), Path(tmp).resolve(), source, stop, damage,
                              args.connections, size, piece_size, args.coalesced)
                    except Exception as error:
                        raise RuntimeError(f"seed={args.seed} trial={index} stop={stop} damage={damage}") from error
                print("PASS trial", index, "seed", args.seed, "stop", stop, "damage", damage, flush=True)

    lanes = min(args.trials, args.workers)
    with ThreadPoolExecutor(max_workers=lanes) as pool:
        list(pool.map(batch, [cases[i::lanes] for i in range(lanes)]))
    print("PASS", args.worker, args.trials, "recoveries")
