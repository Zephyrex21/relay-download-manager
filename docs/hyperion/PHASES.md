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
- Initial hosted run [50785957234](https://github.com/Zephyrex21/relay-download-manager/actions/runs/50785957234) failed the undo destination assertion. The regression harness now canonicalizes the Windows temporary root, matching the existing transfer runner. Strict folder equality and file-content assertions remain. Hosted rerun pending.
- Next isolate the runtime and verify side-by-side migration and rollback. No public release or writes to installed user data.
