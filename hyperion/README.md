# Isolated engineering probes

These projects are never called by the 8.x installer, desktop or extension. Core, Lab and Probe can be built offline. The optional 9.0 Preview package restores runtime packs from NuGet through build-hyperion.ps1. Use a development checkout on Windows and a .NET 10 SDK. No global runtime switch is required.

## Transport checks

```powershell
dotnet publish hyperion/Lab -c Release -o app/bin/lab --configfile hyperion/NuGet.Config
python lab/transport.py --host (Get-Command dotnet.exe).Source --driver app/bin/lab/Relay.Lab.dll
```

Use the x86 host for the second architecture. Replace lab/transport.py with lab/recovery.py for the checkpoint test. That test kills only its own disposable child process after the first committed range. Select --loopback for fixed transfers, --measure for timing or --resume for trusted recovery. The --file, --queue and --global cases set a 2 MiB/s budget. The --retry case permits one retry. Test scripts supply disposable destinations. Use lab/splitting.py with the same arguments for the --split experiment. Use lab/storage.py for missing metadata, stale names, hard links and finalization conflicts on a Windows file system supporting hard links. Use lab/fairness.py for a seven-worker download sharing a rate limit with a single worker. The production app never selects this path.

## WPF compatibility

Build the legacy app with `./app/build.ps1` from the repository root. Use the SDK's own desktop runtime, or pass the matching host from a private runtime directory.

```powershell
dotnet publish hyperion/Probe -c Release -o app/bin/probe --configfile hyperion/NuGet.Config
python hyperion/tests/compat.py --host (Get-Command dotnet.exe).Source --probe app/bin/probe/Relay.Probe.dll --arch x64 --version 8.3 --legacy app/Relay.exe
```

For x86, pass an x86 dotnet.exe with Windows Desktop installed, change the architecture argument to x86 and choose app/bin/x86/Relay.exe. To exercise earlier schemas, use version 8.0 or 8.2 and the verified matching standalone executable. Only regenerate golden XML when deliberately capturing a reviewed legacy schema.

The driver creates a synthetic library and two parts using the actual legacy assembly. It compares the schema to a checked-in fixture and adds an unknown element. The adapter accepts a private offline root containing library.xml and the matching part folders. It never resolves destinations stored inside the library. It preserves the original XML bytes, compares file digests, stages a separate directory and shows a read-only WPF grid. Unknown or damaged partial data is withheld. Indexing a library does not certify remote identity, a valid resume or durable storage.

Rollback in this experiment means abandoning the candidate. The test intentionally damages the candidate, then loads the untouched source with the old binary. There is no live cutover or registration change. Never use the probe for an installed library. Moving live folders, importing files from external volumes and encrypting secrets require separate design and tests.
