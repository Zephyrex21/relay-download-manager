# Relay 9.4.1 engineering and competitive audit

Scope is published Flux Stable `v9.4.1` at `c007b08`. Scores reflect Windows download-manager use, using release evidence, targeted source review and published capability documentation. Scores are judgments. Performance rankings require a same-run comparison.

| Area | Weight | Score | Confidence and evidence |
| --- | ---: | ---: | --- |
| Throughput and connections | 18% | 7.0 | Medium. Standard supports bounded adaptive HTTP ranges. Hyperion pools connections and uses its own range planner. In the current matched CLI trial Prism 1.4.6 led all tested elapsed medians. Desktop and WAN rankings remain unmeasured. |
| CPU, RAM, disk and network | 10% | 7.0 | Medium-low. Flux Standard used 36.87 MiB median sampled peak in one 64 MiB series. A paired headless desktop-bridge run measured 25.46/35.48 MiB peak commit and 128/64 MiB logical staging for Standard/Hyperion. WPF idle, physical disk writes and WAN behavior remain open. |
| Scheduler | 10% | 8.5 | High for the fixture. Origin cooldowns, limits, priorities and aging have direct tests. The saturated benchmark covers blocked scans. Mixed real queues need p95 admission latency. |
| Integrity and recovery | 15% | 8.5 | High for automated scenarios. Hyperion checks ranges, validates saved blocks, flushes checkpoints, verifies output and reserves disk through the desktop. Standard preserves compatible partials and checks representation metadata. Native disk loss, sleep and power failure remain open. |
| Companion | 12% | 7.0 | Medium. Persistent desktop queue acceptance, idempotent request IDs, browser fallback and live status are tested in Chromium fixtures. Browser-store onboarding, Firefox and a wider real-site matrix are gaps. |
| Protocols and media | 10% | 6.5 | High. HTTP/HTTPS, anonymous FTP and bounded authorized HLS/DASH VOD. Optional x64 FFmpeg covers selected local processing. No torrent/magnet support or general site extraction. |
| Security and privacy | 8% | 7.0 | Medium. Local native messaging, authorization, extension origin checks, published hashes and restricted media paths. Unsigned installers, complete SBOM and exact resolved dependency advisory coverage remain gaps. |
| Windows compatibility | 5% | 8.5 | High for x64/x86 and native ARM64 CI. Flux in-place upgrades from 9.4.0 passed on all three architectures. Native 100%/200% scaling and additional real-device coverage are open. |
| Desktop and popup UX | 7% | 7.5 | Medium. Search, queues, filters, accessible status labels and recoverable downloads are useful. Developer-mode Companion setup raises friction. Narrator and assistive-technology coverage need completion. |
| Maintainability and distribution | 5% | 7.0 | Medium-high. Exact-source releases, verified public assets, architecture-specific CI, versioned docs and a responsive archive are strengths. Desktop engine responsibilities span large partial classes. Root licensing and signing need maintainer decisions. |

**Weighted rating: 7.44/10.** Important measurements are in the [benchmark ledger](../../BENCHMARKS.md). CI native browser coverage uses controlled pages, and laboratory throughput is not WAN throughput. Public 9.4.1 distribution and provenance are documented in the [release notes](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.4.1).

The Standard engine owns queue scheduling, host cooldowns, connection budgets and multipart HTTP/anonymous FTP. Hyperion delegates eligible transfers to a checksum-verified external worker and keeps scheduling, rate limits and disk approvals in the desktop. The worker/desktop split protects the queue from worker faults. It also creates a startup and IPC cost. Earlier attempts at checkpoint batching, larger hash reads and approval fast paths did not justify changing durability or rate-limit behavior.

## Competitor matrix

Version and feature columns come from public project or vendor sources. They do not certify runtime behavior.

| Product | Verified version or release model | Documented strengths |
| --- | --- | --- |
| Relay | 9.4.1 | Native Windows x64/x86/ARM64, explainable transfer plans, queue aging and safe failed-handoff recovery. [Release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.4.1) |
| Prism | 1.4.6 | Firefox and Chromium integration, FTP/FTPS, HLS/DASH, torrents, site grabber and CLI. [Source and docs](https://github.com/FortoGraphy/prism-download-manager/tree/v1.4.6) |
| AB Download Manager | 1.12.0 | Queue scheduling, speed limits and Firefox/Chromium browser extensions. [Source and docs](https://github.com/amir1376/ab-download-manager/tree/v1.12.0) |
| Gopeed | 2.1.0 | HTTP, FTP variants, HLS, torrents, magnets, ed2k and browser integration. [Source and docs](https://github.com/GopeedLab/gopeed/tree/v2.1.0) |
| Motrix | 2.7.3 | HTTP, FTP and torrent/magnet support with browser handoff and a shared CLI. [Source and docs](https://github.com/agalwood/Motrix/tree/v2.7.3) |
| XDM | 9.0.13 | Stream format and audio selection, browser extension, torrents, scheduling and Windows ARM64. [Source and docs](https://github.com/subhra74/xdm/tree/9.0.13) |
| Ghost Downloader | 4.7.3 | Torrent/magnet, FTP, HLS/DASH, in-place URL editing and RPC. [Source and docs](https://github.com/XiaoYouChR/Ghost-Downloader-3/tree/v4.7.3) |
| IDM | 6.43 build 21 | Mature Windows integration, browser video panel, scheduler and site grabber. [Changelog](https://www.internetdownloadmanager.com/news.html) · [Features](https://www.internetdownloadmanager.com/features.html) |
| Free Download Manager | 6.38.0 for Windows | BitTorrent, magnets and integrated Chrome, Firefox and Edge setup. [Downloads](https://www.freedownloadmanager.org/download.htm) |
| JDownloader 2 | Rolling updates | LinkGrabber, file-host plugins and package-based link management. No tested revision was pinned. [LinkGrabber](https://jdownloader.org/knowledge/wiki/glossary/linkgrabber) |

## Recommended delivery sequence

| Milestone | Benefit | Effort / risk | Acceptance criteria |
| --- | --- | --- | --- |
| 9.5 Dev 1 · Measurement | Find the biggest real cost before tuning | Medium / low | Interleave pinned builds on identical hardware for small, medium and large objects. Keep failures, hashes and variation. Add process-tree CPU/RAM, disk I/O and request counts. Keep speedups only when repeatable. |
| Dev 2 · Companion recovery | Reduce duplicate transfers and uncertainty after disconnects | Medium / medium | Native Chrome, Edge and Brave pass browser resume, desktop absence and worker restart without losing a recoverable copy. Keep cookies in the browser. Evaluate Firefox before committing to new permissions or a store release. |
| Dev 3 · Release hardening | Improve trust and crash confidence | Medium / low | Produce a traceable SBOM from the exact resolved build, archive it with the CI evidence, test mounted-disk and shutdown recovery, and validate Authenticode on a clean host when credentials exist. |
| Dev 4 · Protocol compatibility | Broaden authorized media with clear boundaries | Medium / medium | Byte-identical output for accepted static DASH segments, explicit rejection for unsupported/protected examples, and tests for changed content and cancellation. Evaluate torrent scope and licensing separately. |
| Dev 5 · Accessibility and onboarding | Make the current product easier to adopt | Medium / low | Fresh users pair Companion with no profile loss. Narrator reads transfer progress. Native 100%/200% checks keep controls reachable and show no clipping. |
| Dev 6 · Integration | Stabilize three architectures and support handoff | Medium / medium | Exact candidate CI and real-browser smoke suite pass. Scope matches documentation. Site and release links pass without disturbing older assets. |
| RC1 | Exercise upgrade and rollback before release | Medium / low | Each exact RC setup preserves stable settings and partials, passes checksum checks, and records pending manual gates explicitly. |
| Stable | Promote only the validated candidate | Low / medium | Review final tag and assets, resolve release gates, require publication authorization and preserve 9.4.1 for rollback. |

Defer a new platform port, paid distribution, automatic archive extraction and a full torrent subsystem until reliability, trust and install friction improve. Prefer explicit user-provided fresh authorized links and validated checkpoints to automated credential transfer.

For Firefox, first confirm an equivalent filename-resolution event strategy and split its native-host registration from Chromium. Firefox uses an extension identifier and its own native messaging host authorization format. Exercise opt-in permissions, download fallback and restart recovery before shipping an adapter. Direct Chromium ZIPs use the established extension identity. Store submissions need confirmed store IDs, privacy and permission review, and a validation pass against the corresponding desktop registration. No store package or account is assumed approved.

## Pass 2 decisions

- The hosted repeat confirmed the transfer gap with Prism 1.4.6. At 1 GiB and 30 ms per GET, Relay issued 257 requests and Prism issued 27. Measure the effect of separating request sizes from durable checkpoint boundaries before changing either. Any retained change needs repeatable wall-time and CPU results, bounded retry work, and identical output after interruption. At 4 MiB, measure desktop verification and worker initialization end to end before considering a shared worker. [Benchmark evidence](../../BENCHMARKS.md#pass-2-independent-windows-runner)
- Explicit queue-status reconciliation now tolerates one transient native response loss. Expiring URLs need a separate recovery flow in which the user supplies a fresh authorized URL and Relay confirms the remote object before reusing bytes. Match a strong validator and length or restart safely. Browser fallback must remain available throughout.
- The HLS compatibility change accepts same-origin extensionless segment URLs with the existing MPEG-TS checks. Broader media coverage still needs authorized fixtures, bounded processing, and a clear fallback for unsupported inputs.
- MonoTorrent is an MIT-licensed .NET candidate for an opt-in torrent feasibility test. Before selecting a dependency, review distribution licensing, supported architectures and native dependencies. Acceptance requires user consent, controlled peer fixtures, safe torrent filenames and destinations, verified pieces, and predictable pause and cancellation. [MonoTorrent source and license](https://github.com/alanmcgovern/monotorrent)
- Keep extraction and post-download actions out of this candidate. A first implementation would need explicit opt-in, bounded writes, isolated destinations, and tests for malformed archives, collisions and cancellation. Expand queue rules only after identifying a specific current workload that the existing scheduling and destination controls handle poorly.
