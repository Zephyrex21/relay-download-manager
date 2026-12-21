# Engineering log

## P0 · Baseline

Baseline commit `3b6e3ba818d4e24e68acea0e8300fb718e6b9bb1`. Its local Git ZIP archive SHA-256 is `50C0E10F01DA7B85A327BDE5710413C39CE58A1925EF2EE2E9540ED09FD8E7CD`. The commit is authoritative across Git versions. Build products have compiler-generated IDs and timestamps. Reproduce the tests and source, not identical binary hashes.

- Reconciled the plan against tracked implementation. See [audit](AUDIT.md), [roadmap](../../ROADMAP.md), [architecture](../../ARCHITECTURE.md) and [security](../../SECURITY.md).
- Preserve the older local proposal in docs/ROADMAP.md outside the tracked roadmap. No existing executable, persisted library or public download changed.
- Baseline Windows CI and the loopback suite already exist. Next add measured end-to-end completion and require the lab in CI. No comparative delta yet.
