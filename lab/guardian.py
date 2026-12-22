"""Seeded process interruptions after committed blocks on a disposable download."""
import argparse
import hashlib
import json
from pathlib import Path
import random
import tempfile

from fixture import serve
from large_resume import transfer


def check(worker, root, source, stop, damage):
    base, digest, requests = source
    url = base + "/range"
    output = root / "hyperion.bin"
    transfer(worker, root, url, digest, False, crash_after=stop)
    meta = json.loads((root / "hyperion.bin.partial.json").read_bytes())
    saved = {int(key) for key in meta["Pieces"]}
    if output.exists() or saved != set(range(stop)):
        raise RuntimeError(f"unexpected state after checkpoint {stop}: {saved}")
    if damage is not None:
        with (root / "hyperion.bin.partial").open("r+b") as data:
            data.seek(damage)
            changed = data.read(1)[0] ^ 1
            data.seek(damage)
            data.write(bytes([changed]))
        saved.remove(damage // 1048576)
    requests.clear()
    transfer(worker, root, url, digest, False)
    expected = sorted(f"bytes={i*1048576}-{(i+1)*1048576-1}" for i in range(8) if i not in saved)
    actual = sorted(r for _, r in requests if r != "bytes=0-0")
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
    args = parser.parse_args()
    if args.trials < 1:
        parser.error("trials must be positive")
    rng = random.Random(args.seed)
    with serve(8) as source:
        for trial in range(args.trials):
            stop = rng.randint(1, 7)
            damage = rng.randrange(stop * 1048576) if trial % 2 else None
            print("Trial", trial + 1, "seed", args.seed, "stop", stop, "damage", damage, flush=True)
            with tempfile.TemporaryDirectory() as tmp:
                check(args.worker.resolve(), Path(tmp).resolve(), source, stop, damage)
    print("PASS", args.worker, args.trials, "recoveries")
