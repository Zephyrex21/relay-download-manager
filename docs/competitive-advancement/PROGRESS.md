# Relay competitive advancement

Baseline is the public 9.4.1 release at `c007b0825de9720d80d996bfae1d9e11d22ae5cf`. Development is isolated on `relay/competitive-advancement`. The release and website stay on 9.4.1.

| Phase | Status | Evidence and next work |
| --- | --- | --- |
| 1 · Performance | In progress | Published x64 Standard, scheduler and 1 GiB Hyperion measurements recorded. A pinned Prism 1.4.6 comparison is staged in the existing Windows workflow. Require reproducible evidence before changing the engine. |
| 2 · Companion | Focused implementation | When a user resumes a captured copy from browser Downloads, Companion asks Relay to pause its matching job and warns if it cannot confirm the pause. The browser transfer continues. Node fixtures cover confirmation and host failure. Real Chrome, Edge and Brave integration is still required for this change. |
| 3 · Hardening | Focused implementation | Release evidence inventory and a fail-closed Authenticode preparation script. Trusted signing, machine-readable SBOM, complete dependency advisory matching, Narrator, native scaling and mounted-disk tests remain open. |
| 4 · Protocols and media | Focused implementation | Accept a static DASH adaptation-set SegmentList for its single representation. Regression fixtures cover identical output, ambiguity and origin rejection. Broader protocols still need a feasibility review. |
| 5 · Adoption | Focused implementation | README onboarding, contribution and reporting instructions, and a weighted competitive audit and roadmap. Store submissions and release promotion remain deferred. |

The [benchmark ledger](../../BENCHMARKS.md) records commands, scope and raw samples. Published 9.4.1 installers are unsigned. Native 100% and 200% scaling, Narrator and mounted disposable-disk recovery remain unverified.
