# Verified download measurements

## Published 9.4.1 Windows baseline

The x64 desktop and worker came from published setup SHA-256 `7ac766e4167beacf41415aa2964925dc38d9b5f25a0218e0186c8b78cf49c00b`. Desktop SHA-256 is `b02be186685e137d8cbfbf80bf687363586c03e964408eff3b569f92b74a06b0`. Worker SHA-256 is `2e35a98b50c289e6537c08788b5c8c8787cf8ad400b66b234794cf90047cfc00`. Local Windows 11 build 26300 ran the loopback fixtures with background activity and disk cache uncontrolled.

| Fixture | Elapsed | Throughput | CPU | Peak working set |
| --- | ---: | ---: | ---: | ---: |
| Standard, 64 MiB, 35 ms delay per response, four configured connections and adaptive ranges | 1.959 s median (1.556–2.970 s) | 32.7 MiB/s | 2.187 s median | 36.87 MiB sampled median |
| Hyperion worker, 1 GiB plus concurrent 16 MiB worker on another origin | 21.249 s (one trial) | 48.2 MiB/s | 17.109 s | 54.63 MiB |

Standard made 33 GETs per run. The saturated scheduler took 1,578.79 ms median for 800 passes over 20,000 blocked entries, with a 1,270.03–1,969.32 ms range. Hyperion used 256 data ranges. Its peer used 16 ranges, took 1.849 s, used 1.375 CPU seconds and peaked at 40.87 MiB. All measured outputs matched SHA-256. Hyperion uses immediate acknowledgments, excluding desktop overhead. The different methods preclude ranking the engines.

A separate 10 GiB run with the same released x64 worker completed in 241.496 s (42.4 MiB/s), used 142.406 CPU seconds, peaked at 53.92 MiB and validated all 1,280 expected ranges and the final hash. A 16 MiB job on a separate local origin completed in 0.521 s with 0.562 CPU seconds and a 38.80 MiB peak. This single concurrent observation measures neither forced interruption nor the desktop process tree.

The 4 MiB capped Standard fixture used a 2 MiB/s limit with four configured connections. Five trials gave a 2.153 s median (2.052–2.253 s), 0.796 CPU seconds and a 36.38 MiB sampled peak median. One worker was active at the sampled peak. Guardian seed 941 passed 12 disposable interruption and recovery trials with four connections, including corrupt partial bytes.

```powershell
python lab/baseline.py --app <Relay.exe> --out standard-64.csv --mib 64 --latency-ms 35 --adaptive --case range --reps 5
python lab/baseline.py --app <Relay.exe> --out scheduler.csv --queue-saturated --reps 5
python lab/large_jobs.py <Relay.Hyperion.exe> --mib 1024
python lab/compare_stable.py <Relay.Hyperion.exe> <prism-get.exe> --out comparison.csv
```

[Standard raw samples](lab/results/stable-941-standard-64.csv) · [Capped Standard samples](lab/results/stable-941-standard-capped.csv) · [Scheduler raw samples](lab/results/stable-941-scheduler.csv).

## Published Hyperion worker vs Prism 1.4.6

One Windows 2022 GitHub runner used the exact published Relay worker and Prism's CLI example built at `d23c564209e005a86e151b515910142e4c62a25a`. Every one of 104 outputs, including warmups, matched the fixture SHA-256. The CSVs retain all 1- and 4-connection cases. Elapsed includes startup and client verification. CPU and working set cover the single transfer process. The loopback server and desktop are excluded.

| File, delay, four configured connections | Wall s Relay / Prism | CPU s Relay / Prism | Peak MiB Relay / Prism | GETs Relay / Prism |
| --- | ---: | ---: | ---: | ---: |
| 4 MiB, 0 ms | 0.318 / 0.047 | 0.328 / 0.031 | 35.42 / 10.91 | 5 / 4 |
| 64 MiB, 0 ms | 0.824 / 0.416 | 0.656 / 0.141 | 37.89 / 68.19 | 17 / 10 |
| 64 MiB, 30 ms | 0.863 / 0.499 | 0.531 / 0.156 | 36.98 / 38.09 | 17 / 13 |
| 1 GiB, 30 ms | 10.514 / 9.407 | 6.219 / 2.734 | 54.61 / 11.57 | 257 / 27 |

Prism had lower median elapsed and CPU time in every tested case. The 1 GiB median wall gap was 11.8% relative to Prism. Prism used 9 distinct TCP connections over the 1 GiB trial at the four-connection setting, while Relay used 4. These are lifetime connection counts and do not establish concurrency. The streaming server generated 1 GiB data on demand. Validate on a second host with recorded disk I/O, then profile startup and per-block durability before changing engine behavior. No transfer optimization was retained.

[Exact workflow](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53253162794) · [4 and 64 MiB trials](lab/results/stable-941-vs-prism-146-64.csv) · [1 GiB trials](lab/results/stable-941-vs-prism-146-1024.csv).

### Pass 2 independent Windows runner

A fresh hosted Windows job reran the same procedure with the same published Relay worker and pinned Prism source. All 104 outputs, including warmups, again matched the expected SHA-256.

| Four configured connections | Wall s Relay / Prism | CPU s Relay / Prism | Peak MiB Relay / Prism | GETs Relay / Prism |
| --- | ---: | ---: | ---: | ---: |
| 4 MiB, 0 ms | 0.192 / 0.042 | 0.156 / 0.016 | 35.37 / 10.02 | 5 / 4 |
| 64 MiB, 30 ms | 0.768 / 0.574 | 0.297 / 0.141 | 36.47 / 34.83 | 17 / 14 |
| 1 GiB, 30 ms | 10.075 / 8.469 | 4.453 / 1.781 | 54.92 / 11.60 | 257 / 27 |

The earlier elapsed medians shifted between hosted instances even with identical Relay code. Use within-run comparisons for candidate decisions. Physical host identities are unavailable. [Repeat workflow](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53255956653) · [Raw 4 and 64 MiB repeat](lab/results/pass2-stable-941-vs-prism-146-64.csv) · [Raw 1 GiB repeat](lab/results/pass2-stable-941-vs-prism-146-1024.csv)

### Launch, request, pipe and durability boundaries

The same released worker ran locally with one connection, immediate acknowledgments, no added latency and five measured runs per size. Every output was independently verified. No-argument startup is a separate process and includes exit. The descriptor-to-GET interval combines initialization, parsing and connection setup. The worker's journal is published before each saved notification, so that interval includes the preceding write and durable commit. The verification interval includes final flush and readback hashing. These are observed boundaries rather than isolated internal timers.

| Median phase | 4 MiB | 64 MiB |
| --- | ---: | ---: |
| No-argument startup and exit | 224.0 ms | 187.2 ms |
| Spawn call return | 15.5 ms | 15.1 ms |
| Descriptor sent to first GET | 499.2 ms | 434.2 ms |
| First GET to transfer plan | 17.3 ms | 15.2 ms |
| Harness byte acknowledgment service, summed | 2.8 ms | 43.8 ms |
| Last byte acknowledgment to durable saved notification, summed over blocks | 36.8 ms | 171.8 ms |
| Last saved acknowledgment to verified output | 29.4 ms | 217.9 ms |

The isolated worker harness excludes the desktop's verification of the executable and desktop pipe processing. In a separate 11-pair experiment hashing the exact worker under the production read share, the default .NET Framework provider reached 127.8 ms median versus 129.1 ms for CNG and 131.8 ms for the CSP. A 512 KiB streaming buffer reduced median wall time from 127.9 to 120.0 ms with equal sampled CPU. That small isolated shift did not establish an end-to-end benefit.

Four versus one configured connection is not a consistent small-file fast path in the raw data. Standard uses less launch time but a different recovery and staging path. A persistent worker would need explicit per-job lifecycle and state-reset tests, process ownership checks, and a verified-image policy covering the lifetime of the worker. This pass kept current routing and process isolation.

```powershell
python lab/profile_worker_stages.py <Relay.Hyperion.exe> --out worker-stages.csv
```

[Phase samples](lab/results/pass2-worker-stages.csv) · [Provider samples](lab/results/pass2-worker-hash-provider.csv) · [Buffer samples](lab/results/pass2-worker-hash-buffer.csv)

### Pass 3 contiguous-range experiment

The Windows runner interleaved the released Relay worker, the experimental worker at `63f366f` and pinned Prism 1.4.6. Each used four configured connections. The candidate combined adjacent missing checkpoint pieces in one request, with separate hashes, durable flushes and journal commits for every piece. All 84 outputs matched SHA-256, including warmups. The experimental worker passed all eight forced-interruption recovery trials, four of which altered a saved piece.

| Fixture | Wall seconds Relay / candidate / Prism | GETs Relay / candidate / Prism |
| --- | ---: | ---: |
| 4 MiB, 0 ms | 0.274 / 0.283 / 0.048 | 5 / 5 / 4 |
| 4 MiB, 30 ms | 0.340 / 0.341 / 0.110 | 5 / 5 / 5 |
| 64 MiB, 0 ms | 0.910 / 0.940 / 0.488 | 17 / 9 / 11 |
| 64 MiB, 30 ms | 0.876 / 0.946 / 0.534 | 17 / 9 / 13 |
| 1 GiB, 30 ms | 10.919 / 12.939 / 9.644 | 257 / 33 / 27 |

At 1 GiB the candidate cut GETs by 87% and increased median wall time by 18.5%. The wall-time ranges were disjoint across the three timed trials per client. Candidate median CPU fell from 6.922 to 6.672 seconds and peak worker working set changed from 54.879 to 54.379 MiB. Reducing request count alone did not improve throughput. The current policy stays in place. Profile time waiting on serialized journal publication while range streams stay open before another change. [Workflow](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53289227681) · [Raw 4/64 MiB trials](lab/results/pass3-contiguous-64.csv) · [Raw 1 GiB trials](lab/results/pass3-contiguous-1024.csv)

## Published desktop bridge and process-tree costs

The same two released x64 executables ran on an AMD Ryzen 5 4600H Windows host, with one warmup and four measured trials per cell in seeded interleaved order. Each job used four configured connections, 30 ms added latency, and an independent output checksum. The timer covers queue pump through output publication. A Windows job object counts CPU and peak **committed** memory for the harness and child processes, including worker initialization. The logical file footprint is sampled, including partial and assembled outputs. It measures logical lengths, including any sparse ranges. It does not measure physical allocation or disk write throughput. The WPF interface and loopback server are excluded.

| File and engine | Median wall | Median tree CPU | Median peak commit | Median peak logical files |
| --- | ---: | ---: | ---: | ---: |
| 4 MiB Standard | 0.422 s | 0.594 s | 21.86 MiB | 8.00 MiB |
| 4 MiB Hyperion | 1.252 s | 1.609 s | 33.44 MiB | 4.01 MiB |
| 64 MiB Standard | 1.041 s | 1.086 s | 25.46 MiB | 128.00 MiB |
| 64 MiB Hyperion | 2.177 s | 2.875 s | 35.48 MiB | 64.01 MiB |

The result quantifies the local staging trade-off. Standard used about twice the peak logical storage because of multipart assembly. Hyperion used more CPU and time even with fewer GETs in the 64 MiB fixture (17 instead of 33). This comparison does not assign the gap to one cause. It supports measuring worker verification, startup, durable writes and desktop acknowledgments separately before changing any of those guarantees.

A repeat with three measured trials preserved the staging result. Median elapsed time was 0.457/1.332 s at 4 MiB and 1.420/1.924 s at 64 MiB (Standard/Hyperion). All 36 outputs across both repeats, including warmups, matched SHA-256.

```powershell
python lab/profile_desktop.py --app <Relay.exe> --worker <Relay.Hyperion.exe> --out desktop-tree.csv
```

[Raw process-tree trials](lab/results/stable-941-desktop-tree.csv) · [Repeat trials](lab/results/stable-941-desktop-tree-repeat.csv)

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

## P2 exploratory comparison

[Interleaved raw measurements](lab/results/paired-p2.csv) use the same host, legacy executable and 32 MiB input. The experimental engine is commit `2a10ea6` with a timing wrapper on .NET 10.0.16 x64. Pass `--driver app/bin/lab/Relay.Lab.dll --host <absolute-x64-dotnet.exe>` to the benchmark command above after publishing the lab driver. One warm-up per engine/case preceded five randomized repetitions per engine/case. All 36 independent hashes passed. The test uses the non-resumable writer without limits. Each process starts fresh. JIT and initialization costs can affect measured CPU time.

| Case | Legacy median ms (range) | Prototype median ms (range) | Legacy / prototype median CPU ms | Legacy / prototype median sampled working set, bytes |
|---|---:|---:|---:|---:|
| Full-stream fallback | 451 (405–489) | 461 (422–497) | 718 / 546 | 35,651,584 / 35,581,952 |
| One connection | 469 (384–525) | 481 (457–507) | 437 / 890 | 35,631,104 / 35,938,304 |
| Four connections | 468 (443–509) | 441 (403–506) | 515 / 828 | 36,237,312 / 36,536,320 |

The prototype is slower in both one-connection cases. Four workers finish 27 ms sooner at the median but cost 313 ms more CPU. All elapsed-time ranges overlap. The prototype single-stream path skips probing. Its two single-connection cases therefore both make an ordinary GET. Only the legacy path includes queue persistence and Windows zone marking. The prototype adds an explicit data flush. The driver excludes app startup and includes transfer, whole-file verification and publication. This is not feature-equivalent, statistically conclusive or a reason to switch engines.

## P2 splitting experiment

[Raw results](lab/results/split-p2.csv) compare the two non-resumable prototype paths on the same x64 machine. Add `--split --mib 16` to the paired command, choosing a separate CSV. Case order was shuffled with seed 903 after one warm-up per case. The 24 independent hash checks all passed, including warm-ups. All tests used four workers. The parts column records configured workers for these prototype cases. Requests include the probe.

| HTTP/1.1 fixture | Fixed median ms (range) | Split median ms (range) | Median CPU ms, fixed / split | Requests, fixed / split |
|---|---:|---:|---:|---:|
| Ordinary | 337 (329–368) | 329 (313–400) | 718 / 546 | 5 / 13 |
| Slow first range | 1,921 (1,875–1,950) | 693 (673–694) | 2,281 / 906 | 5 / 14 |

The server sleeps 25 ms per 64 KiB only for a data request starting at offset zero. The policy shrinks that request from 4 MiB to 1 MiB and redistributes its unclaimed tail. This intentionally favors shorter initial leases. It does not separate their effect from stealing. Normal timing ranges overlap. The extra requests could regress on high latency or quota-limited hosts. Keep the policy opt-in and test latency and server limits before selecting a default.

## Further evidence required

Use identical conditions and randomized tool order, warm up and run at least five trials per scenario. Record exact hardware, builds, protocol, limits, cache and network. Report medians, variation, CPU, peak and steady RAM, handles, I/O, latency and failed checks. Separate local ceilings from real networks. Cover 1 GiB and 10+ GiB on SSD and HDD, low-memory devices, idle process trees, throttling, fairness, 10,000 jobs and fault recovery. Compare only available licensed versions of Prism, aria2, curl and IDM under equivalent conditions. No competitive benchmark has been run.

## Dev 5 worker cost check

Run with Python on Windows using two already built x64 worker executables. Reverse the arguments for the second series.

```powershell
python lab/worker_cost.py app/bin/dev4-test/x64/Relay.Hyperion.exe app/bin/sample/x64/Relay.Hyperion.exe
```

One x64 Windows PC, 64 MiB deterministic loopback file, four connections, immediate pipe acknowledgments, one warm-up and five measured runs per worker per series, alternating order. Every file matched the fixture hash. Medians include worker startup. Peak working set is sampled at the completion message. The parent harness and desktop UI are excluded.

| Series | Worker | Elapsed seconds (min–max) | CPU seconds | Peak MiB |
| --- | --- | --- | --- | --- |
| A | Dev 4 | 1.500 (1.381–1.707) | 2.313 | 81.25 |
| A | Dev 5 | 1.457 (1.361–1.682) | 2.141 | 81.01 |
| B | Dev 4 | 1.774 (1.680–1.831) | 2.250 | 81.16 |
| B | Dev 5 | 1.758 (1.621–1.902) | 2.109 | 81.19 |

Median worker CPU time was about 6–7% lower here. Elapsed times overlap and peak memory moved in both directions. This small local check cannot establish general throughput or RAM savings.

## Dev 6 range counts

The 129 MiB loopback fixture uses a single connection and pauses after the first saved block. Dev 5 started with 1 MiB blocks and Dev 6 with 2 MiB blocks. On resume Dev 6 kept the original block size. Including the first block, the totals were 129 and 65 data ranges respectively, excluding probes. Both x64 and x86 produced matching SHA-256 digests. This measures request count, not elapsed time. Larger blocks can cost more work after an interruption.

Reproduce with `python lab/large_resume.py <Dev5-worker> <Dev6-worker>`.

## Large file pilot

Run `python lab/large_jobs.py <x64-worker> <x86-worker>` with the local Dev 6 sample builds. Each target ran two independent four-connection workers against separate loopback ports on one 64-bit Windows machine. One server streamed 1 GiB, the other 16 MiB with 10 ms of added latency per request. All four outputs matched the fixture SHA-256 digests. The exact-range run verified 256 and 16 data ranges respectively.

| 1 GiB worker | Elapsed seconds | Worker CPU seconds | Peak working set MiB |
| --- | ---: | ---: | ---: |
| x64 | 18.241 | 21.094 | 93.21 |
| x86 | 20.010 | 20.922 | 83.69 |

These are single observations with a local data generator competing for CPU. They exclude desktop scheduling and cannot establish throughput on real networks or a comparison with 8.x. See the [recovery pilot](docs/hyperion/PHASES.md) for separate interruption checks.

## 10 GiB transfer check

Run `python lab/large_jobs.py <x64-worker> --mib 10240` with the local Dev 6 worker. The 10 GiB file used exactly 1,280 data ranges of 8 MiB each. A second origin served 16 MiB in 16 ranges. Both sets of byte boundaries and final SHA-256 digests matched. The large worker took 335.254 seconds wall time, 172.391 CPU seconds and 94.25 MiB peak working set. Concurrent recovery trials and local data generation affected timing. This single run checks correctness and does not measure comparative speed.

## Direct engine comparison

[Windows run and logs](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50997003749) · [Pinned harness and build recipe](https://github.com/Zephyrex21/relay-download-manager/tree/5e2f468a7e8eb7c36558173a806ce8e1c1f5ec34) · [Reference source](https://github.com/FortoGraphy/prism-download-manager/tree/2942993a047980db16f60f670ef222ebdbdfe9a9)

Relay Dev 6 and the Prism 1.3.4 source tree's prism-get example each ran in a fresh process with a four-connection setting on the same Windows 2022 runner. The loopback server served identical 64 MiB data and delayed each GET by either 0 or 30 ms. Both clients received the expected SHA-256. Independent verification of the file after timing passed for all 28 transfers. Each condition had one discarded warmup per client and six timed runs per client with alternating order.

| Added delay per GET | Client | Median seconds | Min–max seconds | GETs per measured run |
| --- | --- | ---: | ---: | ---: |
| 0 ms | Relay | 1.873 | 1.689–2.752 | 65 |
| 0 ms | Prism | 0.531 | 0.462–1.009 | 10–13 |
| 30 ms | Relay | 1.385 | 1.322–2.879 | 65 |
| 30 ms | Prism | 0.593 | 0.534–1.124 | 13–14 |

Prism finished sooner in both conditions. These observations include process startup and client-specific verification and checkpoint costs. They exclude interactive UI, desktop queueing and internet variability. GET counts exclude HEAD requests. Relay's lower median at 30 ms than at 0 ms is a reason to repeat on other hosts. Isolate startup, per-block flushes and request count before changing block sizing or durability.

## Dev 7 medium-file ranges

On one Windows x64 host, run `python lab/worker_cost.py <Dev6-x64-worker> <Dev7-x64-worker> --mib 64`. The two locally built workers alternated order on the same loopback fixture with four connections and immediate acknowledgments. Each had one warmup and five measured runs. Every completed file passed independent SHA-256 verification.

| Build | Median elapsed seconds (min–max) | Median worker CPU seconds | Median peak MiB |
| --- | ---: | ---: | ---: |
| Dev 6 | 1.486 (1.374–1.923) | 2.156 | 82.36 |
| Dev 7 | 1.243 (1.172–1.333) | 1.734 | 82.13 |

Median elapsed time fell 16.4% on this host. A fresh 64 MiB transfer now uses 16 data ranges plus a probe. Each finished range still requires a durable checkpoint. At interruption each active range can have up to 4 MiB of uncommitted work. The earlier external comparison used a different machine.

## Dev 7 transfer overhead follow-up

An x64 candidate deferred idle timers on synchronous reads and calculated retry delays only when needed. On the isolated 64 MiB loopback run, five measured transfers per build gave median elapsed times of 1.479 s for Dev 7 and 1.680 s for the candidate. Median CPU time was 1.906 s and 1.938 s respectively. The candidate was dropped as a batch. The test did not isolate the cost of either change.

The existing Dev 7 worker made 17 GET requests over four TCP connections on the same 64 MiB loopback fixture. The comparison harness can now report unique TCP connections serving GETs alongside request counts. This check covers connection reuse within a transfer.

[Same-run Windows comparison](https://github.com/Zephyrex21/relay-download-manager/actions/runs/51941526038) used four connections, identical 64 MiB loopback files and the same pinned Prism revision as before. Each client had one warmup and six measured transfers at each delay. All 42 outputs matched the expected SHA-256 digest.

| Added delay per GET | Dev 7 median | Candidate median | Prism median |
| --- | ---: | ---: | ---: |
| 0 ms | 0.742 s | 0.763 s | 0.416 s |
| 30 ms | 0.790 s | 0.791 s | 0.500 s |

Prism led both scenarios. Dev 7 and the candidate each used 17 GETs per run. Prism used 9–14, including warmups. The comparison measures complete CLI processes on one runner. For the next pass, measure time spent waiting for staging and journal flushes, worker startup, and desktop acknowledgments before choosing an optimization.

## Worker startup and bundle compression

A temporary instrumented Dev 7 worker timed 64 MiB loopback downloads at four connections. Each condition had one warmup and six measured runs with the immediate-acknowledgment harness. The startup interval ran from process launch to the first managed marker. Serialization includes writing JSON into the journal stream. Flush time sums staging, journal, and final flush calls. Acknowledgment time includes writing each progress message and waiting for the harness reply. These measurements can overlap across worker threads and do not sum to elapsed time.

| Median cost | 0 ms added per GET | 30 ms added per GET |
| --- | ---: | ---: |
| Startup | 281.90 ms | 275.29 ms |
| Checkpoint serialization | 34.46 ms | 33.00 ms |
| Disk flushes, summed medians | 147.52 ms | 125.11 ms |
| Byte acknowledgments | 155.85 ms | 148.64 ms |
| Other acknowledgments | 7.52 ms | 8.03 ms |

The candidate disables single-file bundle compression. In nine alternating warm starts, median launch-to-exit time with no arguments fell from 274.76 ms to 158.60 ms. Two alternating `lab/worker_cost.py` series used five measured 64 MiB transfers per build with verified output digests.

| Series | Dev 7 elapsed | Candidate elapsed | Dev 7 worker peak | Candidate worker peak |
| --- | ---: | ---: | ---: | ---: |
| 1 | 1.576 s | 1.503 s | 80.93 MiB | 40.97 MiB |
| 2 | 1.554 s | 1.452 s | 81.07 MiB | 41.60 MiB |

Measurements came from one Windows x64 host. The x64 worker grows from 37.75 MB to 73.73 MB and the x86 worker from 34.93 MB to 69.26 MB. Both candidate workers passed 12 four-connection recovery cases. The five publication and simulated disk-full cases also passed with the x64 candidate as the recovery worker. Before the next public build, measure installer size and startup on another machine.

## Dev 9 fast path investigation

A temporary standalone Dev 8 x64 worker recorded elapsed times in the 64 MiB loopback test with four connections and immediate acknowledgments. Six measured runs per condition followed one warmup. All output digests matched. Gate wait sums time across waiting workers, so it can overlap other work and cannot be read as time available to save.

| Median measured cost | 0 ms per GET | 30 ms per GET |
| --- | ---: | ---: |
| Checkpoint gate wait across workers | 194.92 ms | 184.42 ms |
| Byte message and acknowledgment | 146.27 ms | 140.39 ms |
| Staging file flush calls | 113.50 ms | 89.53 ms |
| Journal serialization | 30.50 ms | 32.73 ms |
| Journal flush calls | 26.09 ms | 24.26 ms |
| Journal replacement | 27.71 ms | 24.44 ms |
| Final staged file flush | 0.88 ms | 0.89 ms |

Each candidate ran twice against the locally built Dev 8 engine using `lab/worker_cost.py` with five timed transfers per series and alternating process order. These were separate pairs run on one host. All measured files matched the expected digest.

| Candidate | Series 1 baseline → candidate | Series 2 baseline → candidate |
| --- | --- | --- |
| Group ready checkpoints behind the existing gate | 1.341 → 1.404 s | 1.309 → 1.493 s |
| Generate the checkpoint JSON serializer at build time | 1.029 → 1.048 s | 1.036 → 1.035 s |
| Reuse 64 KiB positional reads for final file hashing | 0.903 → 0.904 s | 0.957 → 0.915 s |

The engine retains one durability acknowledgment per block and one byte approval before each write. The byte protocol also enforces bandwidth and reserved space. Connection pooling was already verified in Dev 8. Next, isolate acknowledgment round-trip latency with the real desktop bridge under capped and uncapped transfer settings before designing any pipelining.

## Dev 10 desktop byte approvals

An isolated instrumented Dev 9 build used the existing `Direct.cs` harness with the real desktop engine, pipe protocol and x64 worker. Each job downloaded a 16 MiB object over four connections. Concurrent jobs used separate loopback origins and shared the desktop's global cap when active. Each condition had one discarded warmup and three measured runs. All 48 outputs matched the fixture SHA-256 digest. Jobs ended with zero reserved bytes and zero worker slots.

Wall time covers the desktop queue pump through completion. Worker byte round trips cover writing each byte message through receiving its approval. Lock wait is time across byte senders queued behind the worker's send lock. Desktop service includes parsing, cap checks, accounting and sending the reply. The throttle column is nested within desktop service. Other acknowledgment time includes plan, checkpoint and completion messages. All columns other than wall time sum activity across jobs and threads before taking medians. They can overlap and are not additive.

| Delay per GET | Global cap | Jobs | Wall ms | Byte messages | Worker byte round trips ms | Worker lock wait ms | Desktop service ms | Throttle ms | Other acknowledgments ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 0 ms | Unlimited | 1 | 1114 | 256 | 43.9 | 9.0 | 13.9 | 6.0 | 57.1 |
| 0 ms | Unlimited | 2 | 1281 | 512 | 119.8 | 40.3 | 25.6 | 8.7 | 145.7 |
| 0 ms | 8 MiB/s | 1 | 2884 | 256 | 1891.4 | 4977.1 | 1850.3 | 1838.1 | 58.4 |
| 0 ms | 8 MiB/s | 2 | 4955 | 512 | 7725.4 | 20939.1 | 7635.6 | 7607.9 | 130.7 |
| 30 ms | Unlimited | 1 | 1203 | 256 | 38.0 | 18.3 | 12.1 | 5.4 | 58.2 |
| 30 ms | Unlimited | 2 | 1488 | 512 | 86.9 | 28.4 | 25.0 | 8.0 | 183.8 |
| 30 ms | 8 MiB/s | 1 | 2917 | 256 | 1856.3 | 4554.6 | 1812.5 | 1798.3 | 55.7 |
| 30 ms | 8 MiB/s | 2 | 5233 | 512 | 7744.0 | 20111.1 | 7637.9 | 7611.8 | 204.9 |

An uncapped single download spent about 3–4% of its wall time in byte round trips. The uncapped results were already near one message per 64 KiB. Under caps, intentional rate enforcement accounted for over 99% of desktop approval time. Pipelining or allocating byte credit would require changes to accounting, live cap changes and cancellation for a small measured opportunity. Keep the current protocol. Profile the full desktop transfer lifecycle before spending more effort on IPC.

## Dev 12 desktop launch and probe

The existing desktop harness ran uncapped 16 MiB loopback jobs over four connections on one Windows x64 PC. Each delay setting had one warmup and five measured transfers per choice in alternating order. Timings use the real desktop bridge and a temporary instrumented worker with the same transfer engine. Every output matched the expected SHA-256 digest. End-to-end covers worker verification through file publication.

| Median stage | 0 ms per GET, default → sequential | 30 ms per GET, default → sequential |
| --- | ---: | ---: |
| Full worker SHA-256 | 251 → 134 ms | 260 → 134 ms |
| Process start call | 15 → 13 ms | 12 → 13 ms |
| Process start to managed entry | 187 → 186 ms | 182 → 178 ms |
| Managed entry to first HTTP send | 120 → 121 ms | 119 → 118 ms |
| First HTTP send to headers | 114 → 112 ms | 141 → 144 ms |
| End-to-end | 1,104 → 979 ms | 1,270 → 1,084 ms |

A separate ten-pair full-file check on .NET Framework measured 219 → 125 ms with the 128 KiB sequential buffer. The digest and file sharing mode were identical. The SHA-256 provider comparison showed inconsistent end-to-end gains, so the provider was kept. The worker still verifies all downloaded content. These local desktop results do not establish a speedup on other machines or WAN connections.
