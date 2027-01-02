"""Interleave the exact release worker and a pinned Prism CLI on the same Windows fixture."""
import argparse
import csv
import ctypes as c
import hashlib
import random
import statistics
import subprocess
import tempfile
import time
from pathlib import Path

from fixture import serve
from worker_cost import Memory, measure


def reference(program, url, digest, mib, connections):
    with tempfile.TemporaryDirectory() as folder:
        start = time.perf_counter()
        with subprocess.Popen(
            [program, url, "-o", folder, "-c", str(connections), "--sha256", digest],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
        ) as process:
            handle = c.c_void_p(int(process._handle))
            memory = Memory()
            memory.size = c.sizeof(memory)
            peak = 0
            while process.poll() is None:
                if time.perf_counter() - start >= 180:
                    process.kill()
                    raise subprocess.TimeoutExpired(program, 180)
                if c.windll.psapi.GetProcessMemoryInfo(handle, c.byref(memory), memory.size):
                    peak = max(peak, memory.peak)
                time.sleep(0.005)
            elapsed = time.perf_counter() - start
            if process.returncode:
                raise RuntimeError("Prism returned an error")
            times = [c.c_uint64() for _ in range(4)]
            if not c.windll.kernel32.GetProcessTimes(handle, *map(c.byref, times)):
                raise c.WinError()
        outputs = [path for path in Path(folder).iterdir() if path.is_file() and path.stat().st_size == mib * 1048576]
        if len(outputs) != 1:
            raise ValueError("Missing or ambiguous Prism output")
        with outputs[0].open("rb") as data:
            if hashlib.file_digest(data, "sha256").hexdigest() != digest:
                raise ValueError("Prism output digest mismatch")
        cpu = (times[2].value + times[3].value) / 1e7
        return elapsed, cpu, peak / 1048576 if peak else None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("relay", type=Path)
    parser.add_argument("prism", type=Path)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--mib", type=int, nargs="+", default=[4, 64])
    parser.add_argument("--latency-ms", type=int, nargs="+", default=[0, 30])
    parser.add_argument("--connections", type=int, nargs="+", default=[1, 4])
    parser.add_argument("--reps", type=int, choices=range(3, 31), default=5)
    parser.add_argument("--seed", type=int, default=941)
    args = parser.parse_args()
    if any(size not in range(1, 10241) for size in args.mib):
        parser.error("fixture size must be 1–10240 MiB")
    if any(count not in range(1, 9) for count in args.connections) or min(args.latency_ms) < 0:
        parser.error("use 1–8 connections and nonnegative latency")
    relay, prism = args.relay.resolve(), args.prism.resolve()
    relay_workers = {"Relay": relay}
    if args.candidate:
        relay_workers["Relay contiguous"] = args.candidate.resolve()
    args.out.parent.mkdir(parents=True, exist_ok=True)
    rng = random.Random(args.seed)
    with args.out.open("w", newline="", encoding="utf-8") as output:
        writer = csv.writer(output)
        writer.writerow(("mib", "latency_ms", "connections", "iteration", "warmup", "client", "seconds",
                         "cpu_seconds", "peak_mib", "get_requests", "tcp_connections", "sha256", "status"))
        failures = 0
        for mib in args.mib:
            for latency in args.latency_ms:
                peers = set()
                with serve(mib, latency_ms=latency, streaming=mib > 128, connections=peers) as (base, digest, requests):
                    for count in args.connections:
                        samples = {client: [] for client in (*relay_workers, "Prism")}
                        for iteration in range(args.reps + 1):
                            order = list(samples)
                            rng.shuffle(order)
                            for client in order:
                                peers.clear()
                                requests.clear()
                                try:
                                    if client in relay_workers:
                                        metrics = measure(relay_workers[client], base, digest, connections=count)
                                    else:
                                        metrics = reference(prism, base + "/range", digest, mib, count)
                                    status = "verified"
                                    if iteration:
                                        samples[client].append(metrics[0])
                                except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as error:
                                    failures += 1
                                    metrics = (None, None, None)
                                    status = str(error)
                                writer.writerow((mib, latency, count, iteration, int(iteration == 0), client,
                                                 *metrics, len(requests), len(peers), digest, status))
                                output.flush()
                        for client, elapsed in samples.items():
                            if elapsed:
                                print(mib, latency, count, client, len(elapsed),
                                      "elapsed min/median/max", min(elapsed), statistics.median(elapsed), max(elapsed))
        if failures:
            raise SystemExit(f"{failures} benchmark trials failed; see {args.out}")


if __name__ == "__main__":
    main()
