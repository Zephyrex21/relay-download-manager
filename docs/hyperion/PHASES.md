# Engineering log

## P0 · Baseline

Baseline commit `3b6e3ba818d4e24e68acea0e8300fb718e6b9bb1`. Its local Git ZIP archive SHA-256 is `50C0E10F01DA7B85A327BDE5710413C39CE58A1925EF2EE2E9540ED09FD8E7CD`. The commit is authoritative across Git versions. Build products have compiler-generated IDs and timestamps. Reproduce the tests and source, not identical binary hashes.

- Reconciled the plan against tracked implementation. See [audit](AUDIT.md), [roadmap](../../ROADMAP.md), [architecture](../../ARCHITECTURE.md) and [security](../../SECURITY.md).
- Preserve the older local proposal in docs/ROADMAP.md outside the tracked roadmap. No existing executable, persisted library or public download changed.
- Audit commit `d0c24c5`. Reproduction commands are in [BENCHMARKS.md](../../BENCHMARKS.md). Ran both the archived build and the following checks under its clean root. The 8.0 public upgrade fixture is hash-checked. All commands below passed locally.

```powershell
python app/tests/packages.py
foreach ($arch in 'x64','x86') {
    $flags = @()
    if ($arch -eq 'x86') { $flags = @('--x86') }
    python app/tests/regression.py @flags
    python app/tests/run.py --release --stress @flags
    python app/tests/run.py --ui --visual @flags
    python app/tests/upgrade.py --published @flags
}
node app/tests/browser.cjs
python app/tests/popup.py
./prepare-website.ps1
```

- Each target passed nine regression cases, the packaged transfer suite including 100 resumed-range trials, desktop interactions and an isolated published 8.0 migration. The UI suite compiles a test harness. Popup actions used simulated browser APIs. Tests on x86 ran under x64 Windows. These are not Guardian crash trials.
- Added the local HTTP fixture, engine driver, two raw series and Windows CI smoke coverage. Timing changed direction between series. No competitive result or 9.x performance delta.
- P0 verified for the pinned baseline. Outstanding coverage includes physical x86, a second host, live site handback, physical power loss, removable media and third-party comparisons. Public HTTPS tests are opt-in and excluded from loopback measurements. Browser native integration is tracked separately in P1.
- Initial hosted run [50785957234](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50785957234) failed the undo destination assertion. The regression harness now canonicalizes the Windows temporary root, matching the existing transfer runner. Strict folder equality and file-content assertions remain. [Hosted rerun 50786415605](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50786415605) passed on commit `a925bc3`.
- No public release or writes to installed user data.

## P1 · Offline compatibility prototype

- Forked from the 8.3 development snapshot. Added immutable contracts, an offline reader, a framework-dependent WPF package, fixture generator, three golden schemas and rollback checks. See [instructions](../../hyperion/README.md). No stable files, data root or installer registration changed.
- Tested the private .NET 10.0.405 SDK and Windows Desktop 10.0.16 runtimes using Microsoft's release metadata and SHA-512. The x86 host needs the Core runtime plus the Windows Desktop runtime. The SDK host includes the x64 desktop runtime. No machine-wide runtime was installed.
- Ran the documented publish and compatibility checks for 8.0 x64, 8.2 Beta 1 x64/x86 and the clean 8.3 development x64/x86. The first x86 golden comparison found ordering differences in XML namespace declarations. Canonical XML comparison fixed the fixture test. Every actual copy is still compared byte for byte by digest, including unknown settings and both partials. All five import, display, rollback and negative-case sequences passed locally. The old binary reopened original state after deliberately corrupting only the disposable candidate.
- The 8.x native messaging fixture passed on both architectures with Chromium 156.0.8078.4, a temporary extension profile and isolated host registration. Ran python app/tests/native.py with and without --x86. Existing installer migration was exercised in P0. The new runtime does not replace the native host or installer.
- Gate verified for offline synthetic snapshots only. Reject unsupported or incomplete pieces. There is no write-back path, no live cutover, no proof of external-volume compatibility and no performance delta. Next test sequential delivery to private staging on loopback.

## P2 · In progress

- Single-stream commit `19a7645`. The lab requires explicit loopback selection. No fallback to the new engine in production. Ten x64 and ten x86 tests covered correct output, redirects, errors, cancellation, bad hashes, truncation and an existing destination.
- Added fixed disjoint ranges using a strong ETag, If-Range and exact status, interval, length and encoding checks. Each reads one rented buffer and awaits its positioned write. Cancellation joins parallel owners before file disposal. Full responses to a probe are consumed from zero. Full responses to subsequent ranges fail closed.
- Ran the expanded [transport suite](../../hyperion/README.md) locally on both architectures. All 24 cases per target passed including odd lengths, 2/4/8 owners, exact request coverage, weak validator fallback, changed representation and interrupted bodies. No final part merge. Profiling and verification against the full P2 gate remain open.
- The separate resume experiment requires a trusted SHA-256. It uses fixed blocks, an exclusive lease and a versioned, source-bound JSON checkpoint. Data flush precedes metadata flush and rename. On restart each claimed block is hashed and uncertain blocks are fetched again. No legacy piece is opened by this transport.
- Ran lab/recovery.py with the same driver and host arguments as lab/transport.py. Seven process kills per architecture after the first published checkpoint verified restart with a different worker count, damaged data, malformed JSON, an identity change, invalid indexes, truncation and a name conflict. No power-loss or full P3 claim. A kill before the initial checkpoint or after rename may still need manual reconciliation.
- [Hosted run 50788056067](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50788056067) passed for checkpoint commit 2a10ea6. The following timing wrapper and [paired series](../../BENCHMARKS.md) in 7ff0376 found higher CPU costs for four workers and overlapping wall times. Keep experimental paths off.
- Added RateBudget and RequestPolicy. Republished the lab and ran transport.py and recovery.py on x64 and x86. All 29 transport cases per architecture passed. At 2 MiB/s, 4 MiB including process startup took 2.36 and 2.20 seconds respectively. Two concurrent 4 MiB files took 4.39 and 4.20 seconds sharing a queue limit, 4.36 and 4.49 seconds sharing an engine limit. These are lower-bound checks, not a fairness or precision benchmark. The fixture verified one retry of each 429 and 503 probe after at least 990 ms for a one-second server delay.
- Both recovery runs repeated the seven kill cases. Each also paused cooperatively after one commitment, restarted with four owners and skipped that block. A competing writer was rejected before any network request. No installed files or partials were involved. Rate and pause checks landed in 54596e1.
- Added a separate --split experiment in SplitRanges.cs. Under a single lock a worker removes its next interval before issuing it. An idle worker can take half of a peer's unissued tail if both sides retain 512 KiB. Two consecutive full fast or slow leases adjust the preferred size between 512 KiB and 4 MiB. Fixed ranges and durable checkpoints remain separate controls.
- Published the lab and ran lab/splitting.py with both runtime hosts. All seven cases per target passed. The fixture observed a second request within the stalled worker's original partition before the first lease finished. Checked exact, gap-free and disjoint intervals, independent digests, odd length, changed identity, cancellation and short bodies. The paired x64 [results](../../BENCHMARKS.md) show a benefit in one constructed case and more requests in both.
- Review found that a checkpoint disappearing during a probe could change the recovery decision. Address this before further optimization. Cross-host fairness, storage fault handling, consent for legacy restarts and representative workload parity remain open.
- [Hosted run 50789531415](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50789531415) passed for 54596e1. Splitting and its evidence landed separately in bf5ddb8.
- Reproduced a checkpoint race on x64. Removing the journal while the probe was pending returned success and rewrote existing staging. The corrected path preserves the reopen decision, checks the open Windows handles and fails on lost metadata. New maps use no-overwrite publication. A failed temporary map publication cleans up its own pending file.
- Published the lab, then ran lab/storage.py with the same host and driver arguments. All six storage cases passed on x64 and x86. Covered lost metadata, a newly occupied journal path, a hard-linked partial, an unowned partial and late destination conflicts on fresh and resumed jobs. After moving the synthetic conflict aside the next request only probed the server, revalidated committed blocks and published the correct file. No physical power or disk failure was simulated. See [limitations](../../SECURITY.md).
- Storage fixes landed in 922592c. The next test exposed a bandwidth imbalance. When a seven-worker job finished 4 MiB, its one-worker peer had written only 999,424 bytes on x64. Each transfer now queues at most one debit at a time. In the next x64 run the single worker finished first and its peer had written 4,079,616 bytes. Both final files matched. This test requires at least 75% of the peer's payload by first completion. It covers one origin and a shared 2 MiB/s limit. Cross-origin fairness is still open.
- Rebuilt the lab. Ran lab/fairness.py, storage.py, splitting.py, recovery.py and transport.py on both x64 and x86 hosts. All passed. This covers an isolated test program. No desktop integration, release, migration of installed data or competitive claim. Next check mixed origins, disk failures and legacy restart decisions before broadening the recovery matrix.

## 9.0.0-dev.1 · Experimental packaging during P2

The owner requested a separate developer setup. This is a sample of the engine in progress. All production URL transfers retain the desktop engine. The companion runs only a local 8 MiB sample. The package uses separate application files, profile, browser identity, host and shortcuts. The original 8.x library is never imported automatically.

Local Windows x64 and x86 process checks passed. Built with build-hyperion.ps1, verified packages.py and preview.py (including Setup /test and the Settings method), and exercised regression.py, run.py --release, run.py --ui --visual, browser.cjs and popup.py. UI checks use a harness. The popup checks simulate sending. The x86 process runs under 64-bit Windows. This is not a completed P2 gate or a stable release. Measure more network conditions before expanding engine selection.

[Main checks](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50843464550) and the [release workflow](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50843464333) passed for 4115824. GitHub published [9.0.0-dev.1](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0-dev.1) as a prerelease with two installers and a checksum manifest. Standalone packages omit the sample and are excluded. The website and README keep the stable, beta and experimental downloads separate. Check their release links with python app/tests/website.py.

## 9.0.0-dev.2 · Opt-in transfers during P2

The desktop can now run one direct HTTPS link per opted-in job. See [usage and reproduction](../9.0.0-dev.2.md) and [handoff design](../../ARCHITECTURE.md#dev-2-desktop-integration).

Local verification used disposable directories on one 64-bit Windows PC. The x86 build ran under 64-bit Windows.

- Both architectures passed package checks, the installed local sample and upgrade, reinstall and removal checks with copies of the published Dev 1 files.
- Each initially passed 18 local scenarios in app/tests/direct.py. Coverage includes range and stream transfers, pause and resume in separate processes, a changed connection count, collision handling, throttling, an incorrect digest, invalid responses, dropped connections, redirects, reserved disk space, cancellation, a retry and a mixed queue. Synthetic staged files tested the verified rename boundary and changed size on restart. These cases simulate saved states rather than cutting power.
- Both public HTTPS checks matched the pinned 7,602-byte README and the curl reference. The 4 MiB loopback pause test reused 1 MiB on restart on each architecture. Neither check measures comparative speed.
- Existing regression and packaged transfer suites passed on x64 and x86. Browser tests passed, including popup tests with simulated extension APIs. Website checks retained the published Dev 1 links.
- The WPF harness initially encountered a library sharing violation on x86 when opening a second reader during a save. The test now takes the same lock as the writer while reopening the file. Desktop checks passed on both targets, including explicit engine selection, the default path and 19 settings pages.

The first hosted Windows run failed before the first request. Reproduced on both local builds by using UTF-8 for the Framework input writer. The worker now detects encoding preambles on the redirected stream. A nineteenth test covers UTF-8 input. Additional local checks on the initial builds included matching a 4,906,536-byte HTTPS package to the SDK cache and exiting the test desktop without shutdown after the first checkpoint. Both architectures resumed without fetching the first block again.

P2 remains open. Next measure per-job worker overhead, transfer fairness and recovery under longer mixed workloads and real storage faults. This build does not change the public release channels.

## 9.0.0-dev.3 · Connection allocation during P2

The desktop reserves slots before probing and gives back the difference when the worker reports its plan. The remaining reservation follows the job until the worker exits.

The share case in app/tests/direct.py uses two connection slots, a 4 MiB single stream limited to 512 KiB/s and a second standard transfer. Both must finish correctly, with the second finishing while the limited transfer is still busy. The published Dev 2 x64 build reproduced the blockage. Dev 3 passed on x64 and x86. This tests scheduling, not internet throughput.

Both target builds passed all 20 local direct-transfer cases, the pinned public HTTPS comparison, package verification and disposable upgrade, reinstall and removal checks using published Dev 2 files. x86 ran on a 64-bit host.

## 9.0.0-dev.4 · Recovery during a range transfer

The new fixture closes a 1 MiB range after 524,288 bytes. The next request must start at byte 524,288 and stop at byte 1,048,575. The test also checks the final file digest. Three negative cases cover a changed ETag, repeated interruption and a 503 consuming the only retry before a disconnect.

Both builds passed 24 controlled desktop cases each and the public HTTPS comparison. On one x64 Windows PC, both architectures passed the local Dev 3 installer upgrade, reinstall and removal checks. In separate processes, each resumed a Dev 3 checkpoint in Dev 4 and reused the first 1 MiB of a 4 MiB test file. The x64 transport, recovery, splitting, fairness and storage lab suites also passed. These checks do not establish performance on other machines.

## 9.0.0-dev.5 · Checkpoint cost and connection sharing

The new tail test holds one of four blocks open until a peer download gets a connection. Three committed blocks must release three slots. Both targets passed all 25 controlled cases, the public HTTPS check, sample, package checks and isolated setup upgrades from Dev 4. On both targets a paused 4 MiB Dev 4 download resumed in Dev 5 without repeating its first completed MiB. The x86 tests ran on 64-bit Windows. See BENCHMARKS.md for the worker measurements.

## 9.0.0-dev.6 · Shared caps and larger blocks

Both builds passed 27 controlled desktop cases each, public HTTPS comparison, local sample, package checks and isolated upgrades from Dev 5. Under both queue and global caps the four-connection and single-stream jobs passed the minimum progress requirement at first completion. Testing used one 64-bit Windows host.

Run `python lab/large_resume.py <Dev5-worker> <Dev6-worker>` for each architecture. The 129 MiB loopback test paused after one completed block and resumed with Dev 6. Both targets kept the legacy 1 MiB block and fetched 128 remaining ranges. Fresh Dev 6 jobs kept their 2 MiB block and fetched 64 remaining ranges. All final digests matched. This confirms request counts for this fixture, not a general speedup or a memory benchmark.

## After Dev 6 · Guardian recovery pilot

Run `python lab/guardian.py <worker> --seed 9007 --trials 12` once per architecture. On one x64 Windows host, both local Dev 6 builds passed the same 12 cases each. Each case killed a disposable worker after it reported a committed block on a single-connection 8 MiB job. Six cases per architecture also changed one byte in a saved block. Each restart fetched exactly the missing and damaged blocks and produced the expected digest. No final file appeared before restart.

These are 12 scenarios repeated on two builds. They cover only the interval after checkpoint commits. Subsequent work extends this pilot below. Phase 2 remains open.

### Publication boundaries

`python lab/publication.py <dotnet.exe> <x64-worker>` built a disposable test copy with the offline .NET 10 SDK. All five checks passed. The test interrupted the second journal update before its explicit flush, after flush before replacement, and just before and after publishing the final file. A fifth case simulated a disk-full exception while writing the journal. In the four pre-publication cases the original Dev 6 worker resumed using the last committed generation and produced the expected digest. After final publication the output already matched. Simulated disk exhaustion does not cover a physically full device or power loss.

### 1,000 seeded checkpoint recoveries

Run `python lab/guardian.py <Dev6-x64-worker> --trials 1000 --workers 6 --seed 9008`. Each lane owns an independent loopback server. The seed determines inputs before parallel scheduling. On one Windows x64 machine all 1,000 distinct trial numbers passed. The test stopped a single-connection worker after one to seven saved blocks of an 8 MiB file. Half the trials also flipped one bit at a randomly chosen saved byte. All restarts fetched exactly the missing or damaged ranges and produced the expected digest. No incomplete final file appeared.

This is a process-interruption result for one architecture and one block size. It does not cover every failure point, device or storage condition. The five publication tests above are separate. Physical power loss, real disk exhaustion and multi-connection interruption coverage remain open.

## Dev 7 · Medium-file transfer cost

Both x64 and x86 setups passed isolated upgrade tests with published and locally built Dev 6 files. Run `python lab/large_resume.py <Dev6-worker> <Dev7-worker>` on each architecture. The 64 and 129 MiB fixtures paused after one saved block. Dev 7 preserved the original 1 and 2 MiB boundaries on upgrade. Fresh jobs used 4 MiB. All eight resumed downloads matched their SHA-256 digests. Additional x64 checks passed at 31, 32 and 63 MiB and in 12 seeded recovery trials. See [timings](../../BENCHMARKS.md#dev-7-medium-file-ranges).

### Concurrent recovery follow-up

Run `python lab/guardian.py <worker> --connections 4 --workers 3 --trials 12 --seed 9071`. The server makes the first four range requests overlap. After abrupt process exit, each restart skips the verified saved ranges and requests precisely the missing ranges. Alternate trials corrupt a committed range, which must be fetched again. The same 12 seeded scenarios passed on both Dev 7 architecture builds on one Windows x64 host. CI runs eight scenarios per architecture.
