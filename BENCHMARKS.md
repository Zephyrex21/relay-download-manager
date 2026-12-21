# Verified download measurements

## 8.3.0-dev.1 baseline

Relay commit `3b6e3ba818d4e24e68acea0e8300fb718e6b9bb1`, legacy x64 engine, local build SHA-256 `0c2511405cd74937e6ced9dfa8b3f683d27c8600e70ad154b841a82f1333bd2b`. Windows 11 Home Single Language 10.0.26300 x64, AMD Ryzen 5 4600H, 12 logical processors, 7,730,500 KiB OS-visible memory, system NVMe SSD, .NET Framework release 534296, Python 3.12.10. No cache flush, machine isolation or WAN shaping. System background activity was uncontrolled.

[Raw run A](lab/results/legacy-3b6e3ba.csv) and [raw run B](lab/results/legacy-3b6e3ba-repeat.csv). Each series has a warm-up per case and five measurements per case in seeded order. Both use the same order and 32 MiB fixture. A logged expected socket resets on idle connections after measurement. B suppresses that idle connection noise. All 36 downloads, including warm-ups, reached completion and independently matched SHA-256 `8f3b350326229f23f7298b3cce0f3a27a5d3544aa9f6d2d3fad64deceb0afe8a`.

| Series | HTTP/1.1 loopback | Median wall ms | Min–max ms | Median CPU ms | Median sampled peak working set, bytes |
|---|---|---:|---:|---:|---:|
| A | Ignored range, fallback | 502 | 488–551 | 734 | 36,057,088 |
| A | One ranged worker | 489 | 456–505 | 562 | 35,880,960 |
| A | Four ranged workers | 652 | 533–1,057 | 828 | 37,322,752 |
| B | Ignored range, fallback | 489 | 443–624 | 812 | 35,999,744 |
| B | One ranged worker | 552 | 479–629 | 531 | 35,979,264 |
| B | Four ranged workers | 509 | 454–719 | 906 | 36,536,320 |

The relative elapsed-time ordering reversed. Four workers consumed more median CPU time in both runs. This is insufficient evidence to choose a policy. The 8.x multipart path assembles a second file. The ignored-range probe may fetch extra bytes. The fixture is in memory. No competitor, modern engine or desktop-idle result is implied.

## Reproduction from the engineering branch

Use a clean directory for the pinned snapshot, with Git, Windows PowerShell or PowerShell 7, the Framework compiler, Python 3.12 and Node. Run from the repository root.

```powershell
$base = '3b6e3ba818d4e24e68acea0e8300fb718e6b9bb1'
$root = 'app/bin/hyperion-p0'
New-Item -ItemType Directory -Force -Path $root | Out-Null
git archive --format=zip --output="$root/baseline.zip" $base
python -m zipfile -e "$root/baseline.zip" "$root/clean"
& "$root/clean/app/build.ps1"
python lab/baseline.py --app "$root/clean/app/Relay.exe" --out "$root/local.csv"
```

A fresh driver process per trial sets one active download, adaptive scheduling off, zero retries and no speed limit. Timing begins immediately before Pump and ends at a terminal non-busy job, including probing, transfer, assembly, supplied digest verification, final move and state save. It excludes process startup, enqueue, and the independent Python recheck. Sampling roughly every 5 ms includes the engine driver and excludes the Python server, desktop and child processes. Working set is sampled, not an exact peak. CPU is process time across threads. Record errors and partial series, never discard failures. The smoke test in CI has one repetition and cannot establish a performance ranking.

## Further evidence required

Use identical conditions and randomized tool order, warm up and run at least five trials per scenario. Record exact hardware, builds, protocol, limits, cache and network. Report medians, variation, CPU, peak and steady RAM, handles, I/O, latency and failed checks. Separate local ceilings from real networks. Cover 1 GiB and 10+ GiB on SSD and HDD, low-memory devices, idle process trees, throttling, fairness, 10,000 jobs and fault recovery. Compare only available licensed versions of Prism, aria2, curl and IDM under equivalent conditions. No competitive benchmark has been run.
