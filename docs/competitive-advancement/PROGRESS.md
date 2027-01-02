# Relay competitive advancement

Baseline is the public 9.4.1 release at `c007b0825de9720d80d996bfae1d9e11d22ae5cf`. Development is isolated on `relay/competitive-advancement`. The release and website stay on 9.4.1.

| Phase | Status | Evidence and next work |
| --- | --- | --- |
| 1 · Performance | In progress | Published x64 Standard, scheduler and 1 GiB Hyperion measurements recorded. A pinned Prism 1.4.6 comparison is staged in the existing Windows workflow. Require reproducible evidence before changing the engine. |
| 2 · Companion | Pending | Validate Chromium handoff and fix confirmed recovery gaps. Keep browser credentials scoped to the browser. |
| 3 · Hardening | Pending | Inventory dependencies, release evidence and missing physical-device checks. Trusted signing needs authorized credentials. |
| 4 · Protocols and media | Pending | Verify support boundaries and select a bounded improvement. Review dependency cost and tests before adding a protocol. |
| 5 · Adoption | Pending | Improve onboarding and contribution guidance. |

The [benchmark ledger](../../BENCHMARKS.md) records commands, scope and raw samples. Published 9.4.1 installers are unsigned. Native 100% and 200% scaling, Narrator and mounted disposable-disk recovery remain unverified.
