<p align="center">
  <img src="website/assets/relay.svg" width="88" height="88" alt="Relay logo">
</p>
<h1 align="center">Relay Download Manager</h1>
<p align="center">Manage, accelerate and organize your downloads on Windows.</p>
<p align="center">
  <a href="https://relay-download-manager.vercel.app"><strong>Official website</strong></a>
  · <a href="https://github.com/Zephyrex21/relay-download-manager/releases/latest"><strong>Download Relay</strong></a>
  · <a href="docs/9.4.1.md#install-or-update-companion"><strong>Companion installation guide</strong></a>
</p>
<p align="center">
  <img alt="Platform: Windows x64, x86 and ARM64" src="https://img.shields.io/badge/platform-Windows%20x64%20%2B%20x86%20%2B%20ARM64-1473EF">
  <img alt="Stable 9.4.1 with Companion" src="https://img.shields.io/badge/stable-9.4.1-1473EF">
  <img alt="Runtime: .NET Framework 4.8" src="https://img.shields.io/badge/runtime-.NET%20Framework%204.8-512BD4">
  <a href="https://github.com/Zephyrex21/relay-download-manager/actions"><img alt="Build checks" src="https://github.com/Zephyrex21/relay-download-manager/actions/workflows/ci.yml/badge.svg"></a>
</p>

## Choose a version

| Version | Use it for |
| --- | --- |
| **Relay 9.4.1 Hyperion Stable with Companion** | Daily downloads on Windows x64, x86 and native ARM64 with optional Companion capture in Chrome, Edge, or Brave. See the [installation, migration and rollback guide](docs/9.4.1.md). |
| **Relay 9.4.1 RC1** | Isolated candidate testing with CI artifacts for x64, x86 and native ARM64. See the [candidate installation and validation checklist](docs/9.4.0-rc.1.md). |
| **Windows ARM64 Preview 1** | Earlier native preview for rollback on Windows 11 on ARM. See the [preview guide](docs/windows-arm64.md). |
| **Relay 9.3.0 RC1** | Earlier prerelease for x64, x86 and native ARM64. See the [RC1 downloads and setup guide](#relay-930-rc1). |
| **Relay 9.2.0** | Previous Stable release. See the [release notes](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.2.0). |
| **Relay 9.1.0, 9.0.0 and 9.1 RC 1** | Previous versions available for rollback. [9.1.0 release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0) · [9.0.0 release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0) · [9.1 RC 1 release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0-rc.1) |

Relay supports direct HTTP, HTTPS and anonymous FTP, with parallel transfers, scheduling and a local download library.

![Relay desktop dashboard](website/assets/active.png)

Relay 9.4.1 is a branding-only update. [Relay Flux assets](docs/branding.md) · [Validation and limitations](docs/9.4.1.md#validation-and-known-limitations)

## Relay Companion

Start in **Browser integration → Enable & open folder**. Use **Check connection** after reloading the matching unpacked extension. Keep the browser copy available while the handoff is uncertain. [Installation and rollback](docs/9.4.1.md#install-or-update-companion)

Companion 2.0 shows progress, speed, and pause, resume and cancel controls for the latest accepted transfer. On approved sites, discover eligible direct media, select files in batches, and choose from formats the page offers. Selected, explicitly authorized, unencrypted HLS and DASH video-on-demand links are supported. [Supported formats](docs/9.3.0-dev.2.md). [Installation, migration and rollback guide](docs/9.4.1.md)

The Windows desktop and Chromium extension communicate through a local native messaging host. Automatic capture is off until you enable it. You can choose file groups, opt in to supported HTTPS installers, set a size threshold and exclude domains. Companion keeps recoverable browser copies during handoff and lets you check whether Relay has finished or switch back to the browser.

Get Companion directly from the [Relay website](https://relay-download-manager.vercel.app/#companion), [GitHub Releases](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.4.1), or the matching Relay Desktop setup. In **Browser integration**, choose **Enable & open folder**. Use **Developer mode → Load unpacked** in Chrome, Edge, or Brave. To update, export the new bundle or replace the files in the existing unpacked folder with the matching release ZIP, then select **Reload** in your browser.

[Companion ZIP (x64/x86)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/Relay-Companion-9.4.1.zip) · [Companion ZIP (ARM64)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/Relay-Companion-9.4.1-arm64.zip) · [Privacy disclosure](https://relay-download-manager.vercel.app/companion-privacy.html)

## Features

- **Transfer engines** — Hyperion uses up to eight connections for eligible HTTPS transfers and verifies saved blocks before resuming. The standard engine supports up to 32 connections when the server supports byte ranges.
- **Queue management** — per-queue concurrency, priorities, weekly schedules and numbered batches with previews.
- **File organization** — automatic categories, search, archived downloads, missing-file recovery and a live file map.
- **Desktop experience** — light and dark themes, custom accent colors, list and card views, mini monitor and 19 settings pages.
- **Browser integration** — opt-in capture, recoverable browser copies, direct-media overlays and live transfer controls.
- **Verification** — SHA-256 validation, optional system antivirus scanning and diagnostic exports.
- **Help center** — 33 illustrated topics, available offline.

### Development branch features

The competitive development branch adds optional clipboard-link detection while Relay is active, four bandwidth profiles in the speed menu and tray, and a tray action to resume paused jobs. It also adds revision selection for public Hugging Face model files and export of matching archived links as a paused-import JSON backup. Link backups contain full URLs and carry up to 500 distinct links per file.

Current development work adds multi-file model review, on-demand SHA-256 matching for completed local library files, and automatic selection of the highest declared bandwidth in supported static DASH tracks. [Development notes](docs/competitive-advancement/PROGRESS.md)

| Light and dark modes | Transfer details |
| --- | --- |
| ![Dark mode](website/assets/dark.png) | ![Transfer details](website/assets/details.png) |

## Download

Relay x64 and x86 require .NET Framework 4.8. Current builds are unsigned. Verify your download and back up your library before updating. Quit Relay before running setup.

Native ARM64 requires Windows 11 on ARM and .NET Framework 4.8.1.

**9.4.1 · Hyperion Stable with Companion**

Hyperion is the default for new single HTTPS links added in the desktop and handles eligible HTTPS captures from Companion. Standard-engine fallback remains available.

- [64-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/Relay-9.4.1-x64-Setup.exe)
- [32-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/Relay-9.4.1-x86-Setup.exe)
- [Native ARM64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/Relay-9.4.1-arm64-Setup.exe)
- [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.1/SHA256SUMS.txt)
- [Upgrade and rollback guide](docs/9.4.1.md)

**Windows ARM64 Preview 1** runs separately from Stable and requires Windows 11 on ARM with .NET Framework 4.8.1. [ARM64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.2.1-arm64.1/Relay-9.2.1-arm64.1-arm64-Setup.exe) · [Matching Companion ZIP](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.2.1-arm64.1/Relay-Companion-9.2.1-arm64.1.zip) · [Checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.2.1-arm64.1/SHA256SUMS.txt) · [Preview notes](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.2.1-arm64.1)

### Previous builds

- **9.4.0** · [Companion ZIP (x64/x86)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/Relay-Companion-9.4.0.zip) · [Companion ZIP (ARM64)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/Relay-Companion-9.4.0-arm64.zip) · [64-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/Relay-9.4.0-x64-Setup.exe) · [32-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/Relay-9.4.0-x86-Setup.exe) · [Native ARM64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/Relay-9.4.0-arm64-Setup.exe) · [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.4.0/SHA256SUMS.txt) · [Release notes](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.4.0)

- **9.3.0** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/Relay-9.3.0-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/Relay-9.3.0-x86-Setup.exe) · [ARM64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/Relay-9.3.0-arm64-Setup.exe) · [Companion ZIP (x64/x86)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/Relay-Companion-9.3.0.zip) · [Companion ZIP (ARM64)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/Relay-Companion-9.3.0-arm64.zip) · [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0/SHA256SUMS.txt) · [Release notes](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.3.0) · [Rollback guide](docs/9.3.0.md)

- **9.2.0** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.2.0/Relay-9.2.0-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.2.0/Relay-9.2.0-x86-Setup.exe) · [Release notes](docs/9.2.0.md)

- **8.2.0** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x86-Setup.exe) · [Release notes](docs/8.2.0.md)
- **9.0.0-dev.7** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x86-Setup.exe) · [Release notes](docs/9.0.0-dev.7.md)

[Release history](https://relay-download-manager.vercel.app/#releases) · [Hyperion test log](docs/hyperion/PHASES.md) · [Benchmarks](BENCHMARKS.md)

## Relay 9.3.0 RC1

RC1 keeps the browser copy recoverable when a handoff conflicts with an existing request. It improves queue scheduling under load and adds queue-aware search and clearer media processing states. For supported video-on-demand downloads, Relay revalidates the source and checks saved segments before reuse.

The RC1 installers are unsigned and use separate desktop profiles. ARM64 requires Windows 11 on ARM and .NET Framework 4.8.1. [Installation and rollback guide](docs/9.3.0-rc.1.md) · [GitHub prerelease](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.3.0-rc.1)

- [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/Relay-9.3.0-rc.1-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/Relay-9.3.0-rc.1-x86-Setup.exe) · [arm64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/Relay-9.3.0-rc.1-arm64-Setup.exe)
- [Companion ZIP (x64/x86)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/Relay-Companion-9.3.0-rc.1.zip) · [Companion ZIP (ARM64)](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/Relay-Companion-9.3.0-rc.1-arm64.zip) · [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.3.0-rc.1/SHA256SUMS.txt)

RC1 supports selected, explicitly authorized, unencrypted HLS and DASH video-on-demand formats. ARM64 and 32-bit Windows support original single-track output. Optional FFmpeg processing requires x64 Windows. [Supported media formats](docs/9.3.0-dev.2.md) · [Dev 6 notes](docs/9.3.0-dev.6.md)

## Build from source

Install the .NET 10 SDK and run these commands from the repository root on 64-bit Windows. The first build downloads runtime packs.

```powershell
./build-hyperion.ps1 -Stable94
python app/tests/packages.py --stable94
```

For native ARM64, add `-Arm64` to the build and `--arm64` to the package check. Find x64 and x86 artifacts in `app/bin/releases/9.4.1/` and ARM64 artifacts in `app/bin/releases/9.4.1-arm64/`.

## Website

The website includes a live transfer simulation, screenshots, release notes, FAQs and the download panel. Prerelease previews retain the published download links. Run the following commands to preview the site locally.

```powershell
./app/build.ps1
./prepare-website.ps1
python -m http.server 8080 --directory dist
```

Open [localhost:8080](http://localhost:8080/) to preview the prepared site.

## Testing

```powershell
python app/tests/regression.py
python app/tests/run.py --release
node app/tests/browser.cjs
```

The interactive desktop suite runs with `python app/tests/run.py --ui` on an available Windows desktop. The legacy upgrade suite requires separately retained historical executable fixtures. [9.4.1 release validation](docs/9.4.1.md#validation-and-known-limitations)

## Repository structure

| Path | Purpose |
| --- | --- |
| `app/` | Native C# download engine, WPF interface and installer |
| `hyperion/` | Hyperion transfer engine, worker, compatibility checks and lab driver |
| `lab/` | Reproducible fixtures, test scripts and measurements |
| `app/Browser/` | Browser extension source |
| `app/Guide/` | Embedded offline guide images |
| `app/tests/` | Transfer, browser and desktop regression checks |
| `website/` | Static product website and visual assets |
| `docs/` | User guide and verification report |
| `.github/workflows/` | Build, test, release and website deployment automation |

Read the [user guide](docs/USER-GUIDE.md) and [contributing guidelines](CONTRIBUTING.md) for more details.

Created by [Zephyrex21](https://github.com/Zephyrex21).
