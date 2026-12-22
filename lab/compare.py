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


if __name__ == "__main__":
    relay, other = map(Path, sys.argv[1:])
    for latency in (0, 30):
        with serve(64, latency_ms=latency) as (base, digest, requests):
            samples = {"Relay": [], "Prism": []}
            for i in range(7):
                for name in (list(samples) if i % 2 else reversed(samples)):
                    requests.clear()
                    elapsed = (measure(relay.resolve(), base, digest)[0] if name == "Relay"
                               else reference(other.resolve(), base, digest))
                    print("VERIFIED", latency, i, name, elapsed, len(requests), flush=True)
                    if i:
                        samples[name].append(elapsed)
            for name, times in samples.items():
                print("RESULT", latency, name, "seconds min median max", min(times), median(times), max(times))
