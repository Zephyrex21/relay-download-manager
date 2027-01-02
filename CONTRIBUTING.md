# Contributing to Relay

Start with the [stable release](https://github.com/Zephyrex21/relay-download-manager/releases/latest), the [Companion setup guide](docs/companion-2.md), and the [development tracker](docs/competitive-advancement/PROGRESS.md). For a Windows bug, report the Relay version and architecture, Windows version, browser and Companion version when applicable, and the exact steps and result you observed.

Use a public, authorized test link or a controlled fixture. Replace private URLs, tokens, cookies and local paths with placeholders. Preserve failing checkpoints and work with copies of your library when testing upgrades or recovery. If the browser still holds the original download, leave it available until the handoff and output are confirmed.

For a code change, add the narrowest regression check that demonstrates the issue. Use the existing fixtures:

```powershell
node app/tests/browser.cjs
python app/tests/website.py
```

The desktop, transfer, recovery and packaging checks are listed in [README](README.md). Run performance comparisons on the same host and include exact binaries, settings, warmups, individual timings, failures and output checksums. See [BENCHMARKS.md](BENCHMARKS.md).

Use GitHub Issues for reproducible reports. Organize adoption feedback around install friction, browser capture, recovery and accessibility. Publish only observations that can be supported by reports or measurements.
