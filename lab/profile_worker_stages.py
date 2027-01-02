"""Observe released worker phase boundaries on a single-connection loopback fixture."""
import argparse
import csv
import statistics
import subprocess
import time
from pathlib import Path

from fixture import serve
from worker_cost import measure


def report(trace, timeline, baseline_startup):
    events = {}
    for name, tick in trace:
        events.setdefault(name, []).append(tick)
    launch = events["launch"][0]
    # With one connection the previous byte acknowledgment belongs to the block being saved.
    last_ack = None
    checkpoint_ms = []
    for name, tick in trace:
        if name == "bytes_ack":
            last_ack = tick
        elif name == "saved" and last_ack is not None:
            checkpoint_ms.append((tick - last_ack) * 1000)
            last_ack = None
    workers_ms = sum((ack - received) * 1000 for received, ack in
                     zip(events["bytes"], events["bytes_ack"]))
    return (baseline_startup,
            (events["spawned"][0] - launch) * 1000,
            (timeline[0][2] - events["descriptor_sent"][0]) * 1000,
            (events["plan"][0] - timeline[0][2]) * 1000,
            len(events["bytes"]),
            workers_ms,
            len(checkpoint_ms),
            sum(checkpoint_ms),
            (events["verified"][0] - events["saved_ack"][-1]) * 1000)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("worker", type=Path)
    cli.add_argument("--mib", type=int, nargs="+", default=[4, 64])
    cli.add_argument("--reps", type=int, choices=range(2, 31), default=5)
    cli.add_argument("--out", type=Path, required=True)
    args = cli.parse_args()
    if any(size < 4 or size > 128 for size in args.mib):
        cli.error("use 4–128 MiB fixtures")
    columns = ("idle_start_exit_ms", "spawn_return_ms", "descriptor_to_first_get_ms",
               "first_get_to_plan_ms", "byte_messages", "harness_ack_service_ms",
               "checkpoint_count", "last_byte_ack_to_saved_total_ms", "last_save_to_verified_ms")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("w", newline="", encoding="utf-8") as output:
        writer = csv.writer(output)
        writer.writerow(("mib", "iteration", "warmup", "cpu_s", "peak_mib", "wall_s", *columns))
        for mib in args.mib:
            samples = []
            network = []
            with serve(mib, timeline=network) as (base, digest, requests):
                for trial in range(args.reps + 1):
                    tick = time.perf_counter()
                    idle = subprocess.run([args.worker.resolve()], capture_output=True, timeout=30)
                    if idle.returncode != 2:
                        raise RuntimeError("Unexpected idle startup result")
                    startup = (time.perf_counter() - tick) * 1000
                    trace = []
                    network.clear()
                    requests.clear()
                    wall, cpu, peak = measure(args.worker.resolve(), base, digest, connections=1, trace=trace)
                    metrics = report(trace, network, startup)
                    writer.writerow((mib, trial, int(trial == 0), cpu, peak, wall, *metrics))
                    output.flush()
                    if trial:
                        samples.append(metrics)
            print(mib, dict(zip(columns, map(statistics.median, zip(*samples)))), flush=True)


if __name__ == "__main__":
    main()
