<p align="center">
  <img src="website/assets/relay.svg" width="88" height="88" alt="Relay logo">
</p>
<h1 align="center">Relay Download Manager</h1>
<p align="center">Manage, accelerate and organize your downloads on Windows.</p>
<p align="center">
  <a href="https://relay-download-manager.vercel.app"><strong>Official website</strong></a>
  · <a href="https://github.com/Zephyrex21/relay-download-manager/releases/latest"><strong>Download Relay</strong></a>
</p>
<p align="center">
  <img alt="Platform: Windows x64" src="https://img.shields.io/badge/platform-Windows%20x64-1473EF">
  <img alt="Version 8.0" src="https://img.shields.io/badge/version-8.0-1473EF">
  <img alt="Runtime: .NET Framework 4.8" src="https://img.shields.io/badge/runtime-.NET%20Framework%204.8-512BD4">
  <a href="https://github.com/Zephyrex21/relay-download-manager/actions"><img alt="Build checks" src="https://github.com/Zephyrex21/relay-download-manager/actions/workflows/ci.yml/badge.svg"></a>
</p>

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

Visit [Releases](https://github.com/Zephyrex21/relay-download-manager/releases) for published builds, or build locally using the instructions below. Relay requires 64-bit Windows and .NET Framework 4.8. Current builds are unsigned.

**8.1.0 Beta 1 · Download recovery**

Keep saved parts while checking a new link, see the extra disk space needed, and recover compatible downloads with a saved checksum. This unsigned preview uses your existing library. Back it up and quit Relay before updating.

[Beta release](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v8.1.0-beta.1) · [Installer](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.1.0-beta.1/Relay-Setup.exe) · [Standalone](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.1.0-beta.1/Relay.exe) · [Checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.1.0-beta.1/SHA256SUMS.txt) · [Test report](docs/8.1.0-beta.1.md)

**Stable · 8.0.0**

- [Windows installer](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.0.0/Relay-Setup.exe)
- [Standalone executable](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.0.0/Relay.exe)
- [SHA-256 checksums](https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.0.0/SHA256SUMS.txt)

## Build from source

On Windows, open PowerShell at the repository root and run

```powershell
./app/build.ps1
```

The build uses the x64 .NET Framework C# compiler and WPF libraries included with Windows. It produces `app/Relay.exe` (standalone) and `app/Relay-Setup.exe` (per-user installer).

## Website

The website includes a live transfer simulation, screenshots, release notes, FAQs and the download panel. Prepare it with the actual local build and checksums:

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
| `app/Browser/` | Browser extension source |
| `app/Guide/` | Embedded offline guide images |
| `app/tests/` | Transfer, browser and desktop regression checks |
| `website/` | Static product website and visual assets |
| `docs/` | User guide and verification report |
| `.github/workflows/` | Build, test, release and website deployment automation |

Read the [user guide](docs/USER-GUIDE.md) and [contributing guidelines](CONTRIBUTING.md) for more details.

Created by [Zephyrex21](https://github.com/Zephyrex21).
