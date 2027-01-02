# Relay competitive advancement

Baseline is the public 9.4.1 release at `c007b0825de9720d80d996bfae1d9e11d22ae5cf`. Development is isolated on `relay/competitive-advancement`. The release and website stay on 9.4.1.

| Phase | Status | Evidence and next work |
| --- | --- | --- |
| 1 · Performance | Baseline complete | Published x64 Standard, cap and scheduler measurements, concurrent 1 GiB and 10 GiB Hyperion transfers, and 12 Guardian recovery trials passed integrity checks. The pinned Prism 1.4.6 run verified 104 outputs. No engine fast path was retained. |
| 2 · Companion | Focused implementation | When a user resumes a captured copy from browser Downloads, Companion asks Relay to pause its matching job and warns if it cannot confirm the pause. The browser transfer continues. Node fixtures cover confirmation, host failure and concurrent receipts. Packaged Edge handoff passed on all three architectures. |
| 3 · Hardening | Focused implementation | Verified release hashing and incomplete CycloneDX inventory plus a fail-closed Authenticode preparation script. Signing, complete advisory and SBOM coverage, Narrator, native scaling and mounted-disk tests remain open. |
| 4 · Protocols and media | Focused implementation | Accept a static DASH adaptation-set SegmentList for its single representation. The local Windows media suite passed identical output, ambiguity and origin rejection, and existing HLS recovery checks. Broader protocols still need feasibility review. |
| 5 · Adoption | Focused implementation | README onboarding, contribution and reporting instructions, and a weighted competitive audit and roadmap. Store submissions and release promotion remain deferred. |

The [benchmark ledger](../../BENCHMARKS.md) records commands, scope and raw samples. Published 9.4.1 installers are unsigned. Native 100% and 200% scaling and actual Narrator remain unverified.

## Initial validation checkpoint

- The local media suite and Companion event tests passed. Disposable Edge and Brave profiles passed popup layout, keyboard reachability and progress checks with a mocked queue. The local Chrome automation did not expose the extension worker, so Chrome remains unverified.
- [x64/x86 CI](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53254275663) and [native ARM64 CI](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53254275378) passed for development code at `cc06e0c75800d463fb0da196abb8e057b1724c0a`, including packaged Edge handoff and bounded media. [x64/x86 development artifacts](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53254275663/artifacts/18448570880) · [Native ARM64 development artifacts](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53254275378/artifacts/18447348866).
- A separate process-tree fixture measured CPU, commit and logical staging space through both released engines. The paired 4 and 64 MiB tests and their repeat verified all 36 outputs. Keep these laboratory measurements separate from WPF working set and physical disk or WAN tests.
- Keep release candidates off the public download channels. Next, verify Chrome on a supported automation build and isolate Hyperion launch, bridge and durable-write costs on a second host.

## Pass 2 checkpoint

- **Dev 1.** An independent hosted runner repeated the pinned Prism comparison with 104 verified outputs. Local worker boundary timings and executable hashing trials are in [BENCHMARKS.md](../../BENCHMARKS.md). No change to routing, process isolation or checkpoint durability was retained.
- **Dev 2.** Chrome for Testing 159.0.8154.112 and Brave 159.1.101.68 passed the isolated native-host handoff suite. Companion now retries one transient loss of queue status by request ID, without replaying the download. [Store and Firefox preparation](COMPANION-DISTRIBUTION.md)
- **Dev 3.** Architecture CI now retains the resolved NuGet evidence and includes a hosted disposable-VHD fixture. Signing eligibility and remaining manual gates are in [RELEASE-EVIDENCE.md](RELEASE-EVIDENCE.md).
- **Dev 4.** The local media suite passed authorized same-origin extensionless HLS segment URLs, with MPEG-TS validation retained. Invalid bytes still withhold the output.
- **Dev 5–6.** Builds remain development artifacts. Store packaging and authorization, trusted signing, actual Narrator, native 100%/200% scaling, and cold power-loss testing remain open. Keep 9.4.1 as Stable.

The executable source under validation is `7784f5a11b156d949b52be187ddd8c618fc433f1`. [Native ARM64 CI](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53257086318) passed. The ARM64 installer and Companion ZIP matched the build manifest after the Actions archive digest was verified. The installer reports ARM64 PE machine `0xAA64` and is unsigned. [ARM64 artifacts](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53257086318/artifacts/18449675465) · [Resolved build inventory](evidence/pass2-win-arm64.cdx.json)

[Windows x64/x86 CI](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53257085583) passed at the same source commit. Packaged native handoff passed in Edge and pinned Chrome for Testing. On a mounted 192 MiB disposable VHD, the real desktop/worker queue refused a low-space resume, preserved the checkpoint bytes, and recovered to the expected SHA-256 after space was freed. The x64/x86 installers and Companion ZIP matched the build manifest after the Actions archive digest was verified. The installers are unsigned, and their PE machine fields match the package labels. [x64/x86 artifacts](https://github.com/Zephyrex21/relay-download-manager/actions/runs/53257085583/artifacts/18448429008) · [Resolved build inventory](evidence/pass2-win-x64-x86.cdx.json)

RC1 remains pending. The [roadmap review](AUDIT.md#pass-2-decisions) records the throughput experiment to pursue next and the remaining boundaries for expiring links, torrents, archive extraction and queue automation.

## Pass 3 checkpoint

- Hyperion's resumable path issues one GET for the range probe and one GET per missing checkpoint piece. A fresh 1 GiB job uses 256 four-MiB pieces, which explains the 257 GETs. The contiguous-range experiment at `63f366f` passed 84 output checksums and eight forced-interruption recoveries. It cut the 1 GiB request count from 257 to 33 but increased median time from 10.919 to 12.939 seconds. The experiment was removed from the branch. [Pass 3 benchmark ledger](../../BENCHMARKS.md#pass-3-contiguous-range-experiment)
- The local SDK search found no usable .NET SDK in the current PATH, standard install folders or development workspace. The experiment uses the existing Windows comparison workflow. The local Companion regression also passed.
- Rechecking the two saved 4 MiB comparisons showed four connections ahead of one on both runners at both latency settings. On the repeat runner, one versus four took 0.211 versus 0.192 seconds at zero delay and 0.340 versus 0.253 seconds at 30 ms. Forcing one connection is unsupported by these results. Routing to Standard or sharing a worker still requires an end-to-end comparison with equivalent recovery and lifecycle guarantees.
- Standard already has [verified replacement-link recovery](COMPANION-DISTRIBUTION.md#recovery-after-a-link-expires). Hyperion keeps a checkpoint tied to the original URL and offers a separate copy when the URL changes. Firefox and store-packaged browser handoff remain unvalidated. Torrent, archive actions and queue automation remain in scope for separate development milestones.
- The [advisory check](RELEASE-EVIDENCE.md#pass-3-advisory-check) covered the 12 NuGet coordinates in the Pass 2 evidence. RC1 still needs bundled-component and advisory review, trusted signing readiness, native DPI and Narrator, and cold power-loss testing on a disposable Windows environment.

## Feature acceleration sprint

- Optional foreground clipboard detection uses Windows change notifications. Relay retains a count and opens the usual review screen only on request. The tray can open clipboard review, resume idle paused jobs, and apply Gaming, Streaming, Balanced or Maximum speed. These profiles use the existing configurable global limit. Scheduled, queue and file limits still apply.
- Public model files accept a Hugging Face model ID or an HTTPS repository URL with a branch, tag or commit. The normal transfer dialog and resumable engine selection handle the download. Archive search results can be exported as an importable, deduplicated JSON link backup. Each backup is limited to 500 links and 2 MB and restores links as paused jobs.
- Existing Standard replacement-link recovery, HLS/DASH, URL deduplication, queue rules, weekly schedules and local statistics remain available. Hash-based duplicate detection, automatic URL refresh, expanded media track selection, network-aware profiles, BitTorrent, Firefox/store packages, extraction and post-download actions remain open. Native clipboard and tray interaction still need a hands-on smoke test.

### PR #38 continuation

- **DASH.** Static MPDs can offer up to eight explicit-list variants in one video track and one audio track. Relay selects the highest declared bandwidth in each supported track and validates alternate segment URLs without requesting them. Existing single-track and inherited lists keep their checkpoint ordering. Encrypted streams, HLS master playlists, independent language tracks and implicit DASH segments remain outside this change. Dual-track output still needs the existing verified FFmpeg on supported x64 Windows.
- **Local duplicate checks.** From a completed file's SHA-256 sheet, choose **Find matching files**. Relay hashes same-size completed and archived candidates on fixed local drives and reports matching paths. It skips links and unreadable files and caps the search at 250 entries and 1 GiB of candidate reads. It makes no changes to files or queue records.
- **Public model batches.** Enter one relative file path per line in Repository files and review an entire revision-pinned batch in the normal download dialog. Repeated paths are filtered and invalid entries reject the list before review. The normal queue handles these direct links.
- **Remaining work.** Torrent and magnet integration still need a dependency and license decision, controlled peer fixtures and validated path handling across architectures. Firefox requires its separate host registration and a reliable capture and fallback adapter. Store packages need an approved install and native-host identity strategy. Automatic URL refresh needs an authorized source for fresh URLs, and Hyperion currently binds its checkpoints to the original URL. Archive extraction and post-download actions need path, quota and Windows internet-origin handling. Network-aware limits and additional queue, analytics and batch/search improvements remain open.
