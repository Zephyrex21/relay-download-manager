<p align="center">
  <img src="website/assets/relay.svg" width="88" height="88" alt="Relay logo">
</p>
<h1 align="center">Relay Download Manager</h1>
<p align="center">Manage, accelerate and organize your downloads on Windows.</p>
<p align="center">
  <a href="https://relay-download-manager.vercel.app"><strong>Official website</strong></a>
  · <a href="https://github.com/Zephyrex21/relay-download-manager/releases/latest"><strong>Download Relay</strong></a>
  · <a href="https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0-dev.7"><strong>Previous Hyperion preview</strong></a>
</p>
<p align="center">
  <img alt="Platform: Windows x64 and x86" src="https://img.shields.io/badge/platform-Windows%20x64%20%2B%20x86-1473EF">
  <img alt="Development 9.0.0-dev.7" src="https://img.shields.io/badge/Hyperion-9.0.0--dev.7-8b5cf6">
  <img alt="Stable 9.0" src="https://img.shields.io/badge/stable-9.0-1473EF">
  <img alt="Runtime: .NET Framework 4.8" src="https://img.shields.io/badge/runtime-.NET%20Framework%204.8-512BD4">
  <a href="https://github.com/Zephyrex21/relay-download-manager/actions"><img alt="Build checks" src="https://github.com/Zephyrex21/relay-download-manager/actions/workflows/ci.yml/badge.svg"></a>
</p>

## Relay 9.0 Hyperion

**Dev 7 · Fewer range requests.** Fresh 64 MiB jobs use 17 requests including the probe.

**Dev 6 · Bandwidth sharing.** Each download gets a turn under a shared rate cap. Large files use fewer requests. [Previous releases](https://relay-download-manager.vercel.app/#releases)

**Dev 5 · Checkpoint efficiency.** Hyperion returns connections to the queue as blocks finish. It calculates block checksums during writes and keeps the final disk verification.

**Dev 4 · Interrupted connections.** When a connection drops during a range transfer, Hyperion can request just the missing bytes. It checks the server’s file identifier before continuing. Restarting Relay still uses verified blocks.

**Dev 3 · Queue efficiency.** Hyperion returns unused connections to the queue as soon as it knows how many a transfer can use. Other jobs can start while a single stream is still running.

**Use [Hyperion Stable](docs/9.0.0.md).** Open **New download** and paste one HTTPS link. It uses Hyperion by default. Uncheck the engine option to use the standard engine. Existing jobs keep their engine.

**Archived preview · 9.0.0-dev.7.** The [Hyperion preview](docs/9.0.0-dev.7.md) installs alongside Relay 8.x with a separate library. Open **Settings → About Relay → Run sample** to transfer and verify an 8 MiB file on your PC. You can also enable Hyperion for a direct HTTPS download. For daily use, choose **9.0.0 stable**.

| Stage | Progress |
| --- | --- |
| Baseline | Rebuilt the 8.3 development source and recorded transfer results on Windows. |
| Compatibility | Tested copying and reopening synthetic 8.0, 8.2 and 8.3 libraries. The first-launch copy from 8.2 into a fresh 9.0 library has separate staging and preserves the original. |
| Transfer engine | Testing parallel writes, pause and resume, bandwidth sharing and work redistribution on x64 and x86. |
| Next | Test storage failures and recovery across 1,000 seeded trials. Measure CPU and memory on more machines. |
| Before release | Verify browser handoff, large libraries, accessibility, upgrade and rollback. Publish comparisons and test opt-in builds before stable. |

[Roadmap](ROADMAP.md) · [Test log](docs/hyperion/PHASES.md) · [Benchmark results](BENCHMARKS.md)

![Relay desktop dashboard](website/assets/active.png)

## Overview

Relay is a native Windows download manager with parallel connections, a flexible queue system and a customizable desktop interface. It handles direct HTTP, HTTPS and anonymous FTP downloads with a local library that keeps settings and transfer history on your computer.

## Features

- **Transfer engine** — up to 32 connections per file when the server supports byte ranges, pause and resume, retry controls and speed limits.
- **Queue management** — per-queue concurrency, priorities, weekly schedules and numbered batches with previews.
- **File organization** — automatic categories, search, archived downloads, missing-file recovery and a live file map.
- **Desktop experience** — light and dark themes, custom accent colors, list and card views, mini monitor and 19 settings pages.
- **Browser integration** — optional local extension and desktop helper for direct file links.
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

**8.2.0 · Previous stable release**

Review links before sending them, check the desktop connection and return eligible captures to your browser. Includes download recovery from 8.1. Reload the updated extension after exporting it from Browser integration.

| Windows | Installer | Standalone |
| --- | --- | --- |
| 32-bit | [Relay 8.2.0 x86](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x86-Setup.exe) | [Relay 8.2.0 x86](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x86-Standalone.exe) |
| 64-bit | [Relay 8.2.0 x64](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x64-Setup.exe) | [Relay 8.2.0 x64](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/Relay-8.2.0-x64-Standalone.exe) |

[Stable release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v8.2.0) · [Checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.2.0/SHA256SUMS.txt) · [Test report](docs/8.2.0.md)

**9.0.0-dev.7 · Hyperion experimental**

[64-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x64-Setup.exe) · [32-bit setup](https://github.com/Zephyrex21/relay-download-manager/releases/download/v9.0.0-dev.7/Relay-9.0.0-dev.7-x86-Setup.exe) · [Release notes and checksums](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0-dev.7)

These setups include the local Hyperion test. Choose one architecture. The preview runs separately from 8.x.

[Previous releases and development builds](https://relay-download-manager.vercel.app/#releases)

## Build from source

To build both Hyperion setups on 64-bit Windows, install the .NET 10 SDK and run these commands from the repository root. The first build downloads runtime packs.

```powershell
./build-hyperion.ps1
python app/tests/preview.py
```

The desktop-only command `./app/build.ps1` omits the Hyperion worker and its local sample. Both builds use the x64 .NET Framework C# compiler and WPF libraries included with Windows. Build on 64-bit Windows. Find both architectures and their checksums in `app/bin/releases/<version>/`. Run `python app/tests/packages.py` to verify them.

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
python app/tests/run.py
node app/tests/browser.cjs
```

The interactive desktop suite runs with `python app/tests/run.py --ui` on an available Windows desktop. The legacy upgrade suite requires separately retained historical executable fixtures. See the [verification report](docs/VERIFICATION.md) for the tested capabilities and remaining limitations of version 8.0.

## Repository structure

| Path | Purpose |
| --- | --- |
| `app/` | Native C# download engine, WPF interface and installer |
| `hyperion/` | Experimental engine, sample, compatibility checks and lab driver |
| `lab/` | Reproducible fixtures, test scripts and measurements |
| `app/Browser/` | Browser extension source |
| `app/Guide/` | Embedded offline guide images |
| `app/tests/` | Transfer, browser and desktop regression checks |
| `website/` | Static product website and visual assets |
| `docs/` | User guide and verification report |
| `.github/workflows/` | Build, test, release and website deployment automation |

Read the [user guide](docs/USER-GUIDE.md) and [contributing guidelines](CONTRIBUTING.md) for more details.

Created by [Zephyrex21](https://github.com/Zephyrex21).
