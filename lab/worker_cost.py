"""Compare two Windows Hyperion workers using identical local files and immediate acknowledgments."""
import argparse
import base64
import ctypes as c
import hashlib
import json
import statistics
import subprocess
import tempfile
import time
from pathlib import Path
from fixture import serve


class Memory(c.Structure):
    _fields_ = [("size", c.c_uint32), ("faults", c.c_uint32),
                ("peak", c.c_size_t), ("rest", c.c_size_t * 7)]


def measure(worker, base, digest, include_startup=False, *, connections=4, trace=None):
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder).resolve()
        fields = [base + "/range", str(root), digest, str(connections), "0", "Relay/Lab", "", "15", "30"]
        start = time.perf_counter()
        if trace is not None:
            trace.append(("launch", start))
        with subprocess.Popen([worker, "--direct"], stdin=subprocess.PIPE,
                              stdout=subprocess.PIPE) as child:
            if trace is not None:
                trace.append(("spawned", time.perf_counter()))
            child.stdin.write(base64.b64encode(json.dumps(fields).encode()) + b"\n")
            child.stdin.flush()
            if trace is not None:
                trace.append(("descriptor_sent", time.perf_counter()))
            handle = c.c_void_p(int(child._handle))
            mem = Memory()
            mem.size = c.sizeof(mem)
            startup = None
            for msg in child.stdout:
                verb = None
                if trace is not None:
                    verb = msg.split(b" ", 1)[0].decode("ascii", errors="replace")
                    trace.append((verb, time.perf_counter()))
                if startup is None:
                    startup = time.perf_counter() - start
                if msg.startswith(b"done "):
                    if not c.windll.psapi.GetProcessMemoryInfo(handle, c.byref(mem), mem.size):
                        raise c.WinError()
                child.stdin.write(b"ok\n")
                child.stdin.flush()
                if trace is not None:
                    trace.append((verb + "_ack", time.perf_counter()))
            if child.wait(timeout=30):
                raise RuntimeError("worker failed")
            elapsed = time.perf_counter() - start
            times = [c.c_uint64() for _ in range(4)]
            if not c.windll.kernel32.GetProcessTimes(handle, *map(c.byref, times)):
                raise c.WinError()
            assert mem.peak > 0
        with (root/"hyperion.bin").open("rb") as result:
            if hashlib.file_digest(result, "sha256").hexdigest() != digest:
                raise ValueError("download digest mismatch")
        results = elapsed, (times[2].value + times[3].value)/1e7, mem.peak/1048576
        return (*results, startup) if include_startup else results


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("workers", type=Path, nargs=2)
    parser.add_argument("--mib", type=int, default=64)
    args = parser.parse_args()
    with serve(args.mib) as (base, digest, _):
        samples = [[], []]
        for i in range(6):
            for j in (i % 2, 1 - i % 2):
                row = measure(args.workers[j].resolve(), base, digest, include_startup=True)
                if i:
                    samples[j].append(row)
                    print(j, *row, flush=True)
        for worker, data in zip(args.workers, samples):
            print(worker, "median elapsed s, CPU s, peak MiB, time to first worker message s", *map(statistics.median, zip(*data)))
