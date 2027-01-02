# Relay competitive advancement

Baseline is the public 9.4.1 release at `c007b0825de9720d80d996bfae1d9e11d22ae5cf`. Development is isolated on `relay/competitive-advancement`. The release and website stay on 9.4.1.

| Phase | Status | Evidence and next work |
| --- | --- | --- |
| 1 · Performance | Baseline complete | Published x64 Standard, cap and scheduler measurements, concurrent 1 GiB and 10 GiB Hyperion transfers, and 12 Guardian recovery trials passed integrity checks. The pinned Prism 1.4.6 run verified 104 outputs. No engine fast path was retained. |
| 2 · Companion | Focused implementation | When a user resumes a captured copy from browser Downloads, Companion asks Relay to pause its matching job and warns if it cannot confirm the pause. The browser transfer continues. Node fixtures cover confirmation and host failure. Real Chrome, Edge and Brave integration is still required for this change. |
| 3 · Hardening | Focused implementation | Verified release hashing and incomplete CycloneDX inventory plus a fail-closed Authenticode preparation script. Signing, complete advisory and SBOM coverage, Narrator, native scaling and mounted-disk tests remain open. |
| 4 · Protocols and media | Focused implementation | Accept a static DASH adaptation-set SegmentList for its single representation. The local Windows media suite passed identical output, ambiguity and origin rejection, and existing HLS recovery checks. Broader protocols still need feasibility review. |
| 5 · Adoption | Focused implementation | README onboarding, contribution and reporting instructions, and a weighted competitive audit and roadmap. Store submissions and release promotion remain deferred. |

The [benchmark ledger](../../BENCHMARKS.md) records commands, scope and raw samples. Published 9.4.1 installers are unsigned. Native 100% and 200% scaling, Narrator and mounted disposable-disk recovery remain unverified.
