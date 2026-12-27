# Relay 9 Hyperion roadmap

[Relay 9.0.0](docs/9.0.0.md) is the stable baseline. The 9.0.x line is for reliability and compatibility fixes. See the [9.1 roadmap](docs/9.1-roadmap.md) for current Companion distribution and stable upgrade requirements.

This is the active engineering roadmap. It supersedes the earlier 8.x proposal for future work. The source plan is the owner-supplied Engineering Master Plan v1.0, SHA-256 `6bb3636b4d616dd6c2980b9b7a66f003f0bdacd980aae6676e3530bf2f028af3`. The original document stays outside the public tree. See [audit](docs/hyperion/AUDIT.md), [decisions](ARCHITECTURE.md), [evidence](BENCHMARKS.md), [threat model](SECURITY.md) and [phase log](docs/hyperion/PHASES.md).

The 9.0.0-dev.1 [experimental package](docs/9.0.0-dev.1.md) exposes a local sample during Phase 2. It is separate from the later alpha, beta and stable milestones. In [Dev 2](docs/9.0.0-dev.2.md), a user can select the engine for a single direct HTTPS download. All other paths retain the existing engine. Phase 2 remains open pending broader recovery tests, mixed workloads and resource measurements.

Work proceeds in order. Verify the exit criteria before advancing. Keep 8.x available, never migrate live data implicitly, and publish only after separate release approval. Native WPF, offline operation, no mandatory service or telemetry and no paid API dependency are constraints.

| Phase | Status | Evidence needed to advance |
|---|---|---|
| 0 Audit | Verified | Rebuild a pinned commit in a clean directory, document dependencies, parity, threats and tests, run the local lab and identify gaps. |
| 1 Compatibility | Verified for offline prototype | Isolated current-runtime WPF and packaging experiments on x86/x64, native messaging, immutable old library and part fixtures, reversible migration and rollback. |
| 2 Transfer engine | In progress | Opt-in reusable HTTP transport. Verify sequential reads first, then strict ranges, bounded positional writes, durable resume and splitting. Prove ownership, cancellation, no merge, correct hashes, backoff, fairness and limits against 8.x. Keep FTP separate. |
| 3 Guardian | Checkpoint trials passed, broader coverage pending | Version and flush the journal, reconcile uncertain bytes, test kill points, corrupt records, full disks, changes and finalization failures. At least 1,000 seeded trials without silent corruption. Power loss is a separate hardware test. |
| 4 Adaptation | Planned | Fixed-policy controls for connection tuning, expiring host summaries, storage and resource feedback. Require measurable benefit without fairness or correctness regressions. |
| 5 Profiling | Planned | CPU, allocations, peak and steady RAM, handles, disk, network and UI latency across low-end and modern hosts. Publish before/after variability and losses. |
| 6 Browser | Planned | Preserve 8.x workflows. Verify origin, IPC authorization, schema limits, replay prevention, duplicate-free fallback and end-to-end browser handback. Evaluate Firefox. |
| 7 Desktop | Planned | Responsive 10,000-job library, accessible layouts, virtualized lists, keyboard, DPI, saved settings and workflow parity. |
| 8 Optional modules | Planned | Only after core results, consider verified mirrors, authorized media, then CLI and local automation. Keep torrents, sharing and other OS ports deferred. |
| 9 Security | Planned | Resolve high risks, exercise cancellation and malformed input, enforce redirect and path policies, redact diagnostics, inventory and verify dependencies and binaries. |
| 10 Comparative verification | Planned | Independent review, security audit, complete compatibility and benchmark matrices, explicit wins, ties and losses. |
| 11 Release | Planned | Opt-in alpha, beta and stable gates. Verify installation, removal, rollback, registration, checksums, signing status and recovery documentation. |

## Work queue after Dev 7

Dev 3–7 extended the opt-in transfer engine with earlier slot release, partial range retries, incremental block hashing, capped bandwidth sharing and larger blocks. The public [Dev 7 notes](docs/9.0.0-dev.7.md) describe usage and limitations. Development builds are milestones within Phase 2. They do not advance the phase number.

1. **Close Phase 2.** The [1 GiB loopback pilot](BENCHMARKS.md#large-file-pilot) covers two local origins. The [10 GiB x64 check](BENCHMARKS.md#10-gib-transfer-check) passed on one host. Compare 8.x and Hyperion on identical large files, mixed origins and throttled links. Measure CPU, RAM, disk I/O, retries, tail latency and the cost of interrupted large blocks. Include x86 and resource-constrained hardware. Test cancellation and verify every file.
2. **Guardian recovery.** The [1,000-trial x64 checkpoint run](docs/hyperion/PHASES.md#1000-seeded-checkpoint-recoveries) and five publication checks passed. Extend randomized interruptions to concurrent writes and final publication. Include storage exhaustion, changed servers and damaged journals. Keep physical power-loss tests separate.
3. **Adaptation and profiling.** Test host-aware tuning against fixed settings, then measure on multiple machines. Keep changes only when benefits reproduce without fairness or reliability regressions.
4. **Product readiness.** Finish browser handoff and test a 10,000-job desktop library, keyboard navigation and display scaling. Consider optional modules after core results.
5. **Release gates.** The [first direct comparison](BENCHMARKS.md#direct-engine-comparison) showed higher Relay elapsed times in both conditions. Profile startup, checkpoint costs and GET counts. Finish the remaining review, comparison and upgrade matrices. Verify rollback and signing status before moving through alpha, beta and stable.
