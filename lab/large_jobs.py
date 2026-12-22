"""Run isolated large-file checks against two independent loopback origins."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from urllib.request import Request, urlopen

from fixture import block, serve
from worker_cost import measure


def run(workers, mib):
    # Each worker has its own process. This isolates transport from desktop scheduling.
    with serve(mib, streaming=True) as large, serve(16, latency_ms=10, streaming=True) as small:
        url = large[0] + "/range"
        with urlopen(Request(url, headers={"Range": "bytes=65535-131070"}), timeout=15) as response:
            if response.status != 206 or response.read() != block(0)[-1:] + block(1)[:-1]:
                raise ValueError("unaligned range mismatch")
        for worker in workers:
            with ThreadPoolExecutor(max_workers=2) as pool:
                jobs = []
                for origin in (large, small):
                    base, digest, requests = origin
                    requests.clear()
                    jobs.append(pool.submit(measure, worker.resolve(), base, digest))
                for job, origin, size in zip(jobs, (large, small), (mib, 16)):
                    elapsed, cpu, peak = job.result()
                    ranges = [r for _, r in origin[2] if r != "bytes=0-0"]
                    unit = 1 if size == 16 else 2 if size == 128 else 4 if size == 1024 else 8
                    width = unit * 1048576
                    expected = [f"bytes={i}-{i+width-1}" for i in range(0, size*1048576, width)]
                    if sorted(ranges) != sorted(expected):
                        raise ValueError(f"unexpected data ranges for {size} MiB")
                    print(f"PASS {worker} {size} MiB sha256 matched, {len(ranges)} ranges, "
                          f"{elapsed:.3f}s elapsed, {cpu:.3f}s worker CPU, {peak:.2f} MiB peak", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("workers", type=Path, nargs="+")
    parser.add_argument("--mib", type=int, default=1024, choices=[128, 1024, 10240])
    args = parser.parse_args()
    run(args.workers, args.mib)
