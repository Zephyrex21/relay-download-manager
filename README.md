<p align="center">
  <img src="website/assets/relay.svg" width="88" height="88" alt="Relay logo">
</p>
<h1 align="center">Relay Download Manager</h1>
<p align="center">Manage, accelerate and organize your downloads on Windows.</p>
<p align="center">
  <a href="https://relay-download-manager.vercel.app"><strong>Official website</strong></a>
  · <a href="https://github.com/Zephyrex21/relay-download-manager/releases/latest"><strong>Download Relay</strong></a>
  · <a href="docs/9.1.0-dev.1.md"><strong>Companion installation guide</strong></a>
</p>
<p align="center">
  <img alt="Platform: Windows x64 and x86" src="https://img.shields.io/badge/platform-Windows%20x64%20%2B%20x86-1473EF">
  <img alt="Companion 9.1.0-rc.1" src="https://img.shields.io/badge/Companion-9.1.0--rc.1-8b5cf6">
  <img alt="Stable 9.0" src="https://img.shields.io/badge/stable-9.0-1473EF">
  <img alt="Runtime: .NET Framework 4.8" src="https://img.shields.io/badge/runtime-.NET%20Framework%204.8-512BD4">
  <a href="https://github.com/Zephyrex21/relay-download-manager/actions"><img alt="Build checks" src="https://github.com/Zephyrex21/relay-download-manager/actions/workflows/ci.yml/badge.svg"></a>
</p>

## Choose a version

| Version | Use it for |
| --- | --- |
| **Relay 9.0.0 Hyperion Stable** | Daily downloads on Windows. Hyperion handles new single HTTPS links by default. See the [upgrade and rollback guide](docs/9.0.0.md). |
| **Relay 9.1.0-rc.1 with Companion** | Testing browser capture in Chrome, Edge, or Brave. The candidate installs separately with its own download library. See the [installation guide](docs/9.1.0-dev.1.md), [preview downloads](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0-rc.1), and [candidate PR](https://github.com/Zephyrex21/relay-download-manager/pull/16). |

Relay supports direct HTTP, HTTPS and anonymous FTP, with parallel transfers, scheduling and a local download library.

![Relay desktop dashboard](website/assets/active.png)

## Relay Companion

The Windows desktop and Chromium extension communicate through a local native messaging host. Automatic capture is off until you enable it. You can choose file groups, opt in to supported HTTPS installers, set a size threshold and exclude domains. Companion keeps recoverable browser copies during handoff and lets you check whether Relay has finished or switch back to the browser.

Get Companion directly from the [Relay website](https://relay-download-manager.vercel.app/#companion), [GitHub Releases](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0-rc.1), or the matching Relay Desktop setup. In **Browser integration**, choose **Enable & open folder**. Use **Developer mode → Load unpacked** in Chrome, Edge, or Brave. To update, export the new bundle or replace the files in the existing unpacked folder with the matching release ZIP, then select **Reload** in your browser.

[Get the unpacked ZIP](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.1.0-rc.1/Relay-Companion-9.1.0-rc.1.zip) · [Privacy disclosure](https://relay-download-manager.vercel.app/companion-privacy.html)

## Features

- **Transfer engine** — up to 32 connections per file when the server supports byte ranges, pause and resume, retry controls and speed limits.
- **Queue management** — per-queue concurrency, priorities, weekly schedules and numbered batches with previews.
- **File organization** — automatic categories, search, archived downloads, missing-file recovery and a live file map.
- **Desktop experience** — light and dark themes, custom accent colors, list and card views, mini monitor and 19 settings pages.
- **Browser integration** — direct-link actions and optional download capture, with a browser fallback.
- **Verification** — SHA-256 validation, optional system antivirus scanning and diagnostic exports.
- **Help center** — 33 illustrated topics, available offline.

| Light and dark modes | Transfer details |
| --- | --- |
| ![Dark mode](website/assets/dark.png) | ![Transfer details](website/assets/details.png) |

## Download

Relay requires .NET Framework 4.8. Current builds are unsigned. Verify your download and back up your library before updating. Quit Relay before running setup.

**9.0.0 · Hyperion Stable**

Hyperion is the default for new single HTTPS links added in the desktop. Browser handoff, batches and other supported protocols use the standard engine.

- [64-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0/Relay-9.0.0-x64-Setup.exe)
- [32-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0/Relay-9.0.0-x86-Setup.exe)
- [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0/SHA256SUMS.txt)
- [Upgrade and rollback guide](docs/9.0.0.md)

### Previous builds

- **8.2.0** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x86-Setup.exe) · [Release notes](docs/8.2.0.md)
- **9.0.0-dev.7** · [x64 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x64-Setup.exe) · [x86 setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x86-Setup.exe) · [Release notes](docs/9.0.0-dev.7.md)

[Release history](https://relay-download-manager.vercel.app/#releases) · [9.1 roadmap](docs/9.1-roadmap.md) · [Hyperion test log](docs/hyperion/PHASES.md) · [Benchmarks](BENCHMARKS.md)

## Build from source

To build both Hyperion setups on 64-bit Windows, install the .NET 10 SDK and run these commands from the repository root. The first build downloads runtime packs.

```powershell
./build-hyperion.ps1
python app/tests/preview.py
```

The desktop-only command `./app/build.ps1` omits the Hyperion worker and its local sample. Both builds use the x64 .NET Framework C# compiler and WPF libraries included with Windows. Build on 64-bit Windows. Find both installers, the unpacked Companion ZIP and SHA-256 checksums in `app/bin/releases/<version>/`. Run `python app/tests/packages.py` to verify them.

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

The interactive desktop suite runs with `python app/tests/run.py --ui` on an available Windows desktop. The legacy upgrade suite requires separately retained historical executable fixtures. See the [stable verification notes](docs/9.0.0.md) and [Companion release checklist](docs/companion-release.md).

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
