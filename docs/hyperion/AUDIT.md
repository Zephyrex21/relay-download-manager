# Phase 0 source audit

The plan describes published 8.2 Beta 1. The latest implementation is `feature/8.3-download-rules` at `3b6e3ba818d4e24e68acea0e8300fb718e6b9bb1`. Main at `7f4c1305308f35c91fa37f705cf9cc46dd4d330a` includes the monitor theme fix. Public 8.0 stable and 8.2 beta are separate from these 8.3 development packages. Use the Git tree, not the adjacent historical workspace or its binaries. The plan's description of other managers supplies no benchmark data.

## Dependencies and parity checklist

A checked item means present in the source baseline. Revalidate it for a replacement engine.

- [x] `app/build.ps1` uses Windows Framework v4 csc and WPF assemblies, Forms, Drawing, XML, Web Extensions, Compression and Microsoft.CSharp. It embeds 33 offline guide images, an icon and four browser files. Two native PE targets each have a standalone app and a setup embedding that app. No project file, NuGet dependency or modern SDK in this build.
- [x] `Desktop.cs`, `Home.cs`, `Panels.cs`, `Surface.cs`, `Glyphs.cs`, `Monitor.cs`, `Workspace.cs`, `Workbench.cs` and `Guide.cs` provide the WPF shell, progress, search, selection, queues, archive, recovery, keyboard controls, themes and guide. UI and transfer state share mutable jobs.
- [x] `Settings.cs` and `Personalize.cs` cover 19 pages including startup, appearance, connections, file storage, proxy, queues, categories, browser capture, repository files, sounds, scanning, history, shortcuts, statistics, backup and diagnostics. Preferences export is a subset of library state.
- [x] `Rules.cs` and `RulePanel.cs` add domain, extension and size conditions, first-match previews, duplicate handling, routing and pending undo. Preserve these 8.3 additions. Browser captures follow their own path.
- [x] `Engine.cs`, `Features.cs`, `Recovery.cs` implement HTTP(S), anonymous FTP, probes, byte ranges, checksums, replacement staging, retries, scheduling, per-file/queue/global caps and archive history. Windows integration includes Internet zone marking and optional antivirus.
- [x] `BrowserBridge.cs` and `Browser/` provide an embedded MV3 extension, native messaging, a current-user pipe, opt-in capture, handoff IDs, receipts and pause acknowledgement. Live browser downloads returning end to end remain unverified.
- [x] `Setup.cs` handles per-user installation, recognized upgrades, shortcuts, registry and uninstall. Existing hashes are specific to prior builds. The 8.x standalone and installed app share state.
- [x] Static `website/` and `prepare-website.ps1` serve separate release channels. CI uses checkout, setup-python, setup-node and upload-artifact. Pages is manual. The tag workflow can stage draft assets. Do not tag an experiment.
- [ ] No production async positional writer, durable journal, transactional import or verified alternative runtime in this baseline.
- [ ] No measured competitor ranking or 10,000-row latency evidence.

## Compatibility and dependencies

| Environment | Baseline or outstanding coverage |
|---|---|
| Windows x64 with .NET Framework 4.8 | Existing target. Local test host is Windows 11 Home Single Language 10.0.26300 x64, Framework Release 534296. |
| Windows x86 | Existing x86 PE builds run under 64-bit Windows. Native 32-bit OS verification is pending. |
| Server 2022 | CI runner selected by the workflow. A runner is not a product support commitment. |
| Other Windows versions, ARM64, network shares and external media | Unverified. No compatibility promise. |
| Browser | Chrome and Edge popup fixtures, Chromium native fixture with a test host. Firefox and live store deployment remain outside verified coverage. |

Legacy production has no externally restored runtime packages. Windows supplies the framework and platform services. Python 3.12, Node, Git, PowerShell and browser executables support tests. Playwright Core and a testing Chromium are optional for native integration. The website includes Inter with `website/assets/OFL-Inter.txt`. No root project license was tracked. Confirm ownership and redistribution terms for code and visual assets, pin action versions to reviewed commits, and generate an SBOM before distribution. No competitor code is imported.

## Separate source review

- Concurrency. The cursor gives a worker a complete fixed piece. The existing per-host setting in Pump limits jobs, not the number of segment requests. A worker fault prevents further claims but peers can remain in flight. Shutdown requests interruption and saves without a durable join barrier. Test quiescence before switching engines.
- Integrity. CheckRange verifies status, exact interval, total, validator, response URI and declared length. The legacy probe and single-stream fallback differ. File length on restart is not proof of durable contents. Completion can precede the last XML save. Reconcile interrupted renames and orphaned state explicitly.
- Regression. Replacing XML by serializing a smaller model can drop fields. Preserve unknown elements, queue timing, validators, relative part boundaries, original names, capture IDs and category overrides. Keep fixtures synthetic. Never import a live library as a test.
- Resource costs. Multipart assembly requires another file and a full copy. Optional whole-file digest adds a read. Threads, UI refresh and synchronous library saves deserve separate profiling before optimization.
