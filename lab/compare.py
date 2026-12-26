"""Compare two process-per-download CLIs with identical local data and expected digests."""
import hashlib
from pathlib import Path
from statistics import median
import subprocess
import sys
from tempfile import TemporaryDirectory
from time import perf_counter

from fixture import serve
from worker_cost import measure


def reference(program, base, digest):
    with TemporaryDirectory() as folder:
        start = perf_counter()
        subprocess.run([program, base + "/range", "-o", folder, "-c", "4", "--sha256", digest],
                       check=True, timeout=120)
        elapsed = perf_counter() - start
        outputs = [f for f in Path(folder).iterdir() if f.is_file() and f.stat().st_size == 64*1048576]
        if len(outputs) != 1:
            raise RuntimeError("missing or ambiguous output")
        with outputs[0].open("rb") as data:
            if hashlib.file_digest(data, "sha256").hexdigest() != digest:
                raise ValueError("reference digest mismatch")
        return elapsed


def report_startup(workers):
    samples = {name: [] for name in workers}
    for i in range(10):
        names = list(workers)
        for name in names if i % 2 else reversed(names):
            start = perf_counter()
            result = subprocess.run([workers[name].resolve()], capture_output=True, timeout=30)
            if result.returncode != 2:
                raise RuntimeError(f"unexpected startup exit {result.returncode}")
            if i:
                samples[name].append(perf_counter() - start)
    for name, times in samples.items():
        print("STARTUP", name, "median seconds", median(times), flush=True)


if __name__ == "__main__":
    relay, other, *baseline = map(Path, sys.argv[1:])
    engines = {"Relay": relay, "Prism": other}
    if baseline:
        engines["Dev9"] = baseline[0]
    report_startup({name: worker for name, worker in engines.items() if name != "Prism"})
    for latency in (0, 30):
        connections = set()
        with serve(64, latency_ms=latency, connections=connections) as (base, digest, requests):
            samples = {name: [] for name in engines}
            for i in range(7):
                names = list(engines)
                offset = i % len(names)
                for name in names[offset:] + names[:offset]:
                    requests.clear()
                    connections.clear()
                    elapsed, cpu, peak = (
                        measure(engines[name].resolve(), base, digest) if name != "Prism"
                        else (reference(other.resolve(), base, digest), None, None)
                    )
                    print("VERIFIED", latency, i, name, elapsed, "CPU s", cpu, "peak MiB", peak, "GETs", len(requests), "TCP connections for GETs", len(connections), flush=True)
                    if i:
                        samples[name].append(elapsed)
            for name, times in samples.items():
                print("RESULT", latency, name, "seconds min median max", min(times), median(times), max(times))
