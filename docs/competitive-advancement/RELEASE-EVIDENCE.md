# Windows release evidence

Use the exact installer packages from a successful Windows x64/x86 and native ARM64 build. Keep the tested commit, workflow run IDs, artifact archive digests, final asset digests and any manual test results in the release notes. An installer checksum confirms file identity. Publisher trust requires Authenticode and a trusted certificate.

## Dependency inventory

| Component | Distribution and evidence |
| --- | --- |
| Desktop and setup | Windows .NET Framework 4.8 (x64/x86) or 4.8.1 (ARM64). The host OS supplies this runtime. |
| Hyperion worker | Self-contained .NET 10 worker, built separately per architecture. Include the runtime notices and retain the SDK version and runtime-pack versions from the candidate build. |
| ARM64 build references | `Microsoft.NETFramework.ReferenceAssemblies.net481` 1.0.3. Build-only package. |
| Companion | Browser extension scripts and assets. Playwright is a test dependency. |
| Inter | Website font accompanied by its SIL Open Font License. |
| FFmpeg | Optional checksum-pinned x64 tool. Relay releases do not bundle it. |

Generate an incomplete CycloneDX inventory with `python app/tests/release_evidence.py <staged-packages> --commit <tested-commit> --run-url <actions-run-url> --nuget-assets <project.assets.json> --out <separate-evidence.json>`. Repeat `--nuget-assets` for each architecture's exact restore records. The generator verifies the files against the manifest and records the supplied run and commit. The output is unsigned evidence and covers the supplied inputs. Full transitive inventory, complete advisory matching and externally witnessed provenance still need a release gate. Confirm a project-wide license with the maintainer before labeling contributions or releases with a project SPDX identifier.

The competitive development workflows retain per-architecture NuGet restore records and a separate CycloneDX artifact. Native ARM64 includes its framework reference restore. The evidence generator supports both exact version forms emitted by NuGet, including `[version, version]`. Restore records can include packs that were available to the build but absent from the final executable. Use the exact restore records alongside the bundle inventory for advisory review. OS-supplied components, optional user-installed software and non-NuGet dependencies still require separate inventory and review.

### Pass 3 advisory check

The public OSV batch endpoint returned no advisory IDs for the 12 distinct NuGet name/version pairs listed in the Pass 2 restore-derived inventory. This checks those exact package coordinates only. Review the corresponding .NET runtime advisories, optional FFmpeg, build tools, bundled components and OS dependencies separately before RC1.

```powershell
$components = Get-ChildItem docs/competitive-advancement/evidence/pass2-win*.json |
    ForEach-Object { (Get-Content $_.FullName -Raw | ConvertFrom-Json).components } |
    Where-Object type -eq 'library' | Sort-Object name,version -Unique
$queries = @($components | ForEach-Object {
    @{ package = @{ ecosystem = 'NuGet'; name = $_.name }; version = $_.version }
})
$body = @{ queries = $queries } | ConvertTo-Json -Compress -Depth 5
$response = Invoke-RestMethod 'https://api.osv.dev/v1/querybatch' -Method Post -ContentType 'application/json' -Body $body
if ($response.results.Count -ne $queries.Count) { throw 'Incomplete advisory response' }
for ($index = 0; $index -lt $queries.Count; $index++) {
    $ids = $response.results[$index].vulns.id -join ', '
    "$($queries[$index].package.name) $($queries[$index].version) $ids"
}
```

## Authenticode

On a controlled Windows release runner, provision an authorized code-signing certificate in the current user's certificate store through the organization's credential process. Install the Windows SDK SignTool. Call `app/sign-installers.ps1` with the verified source folder, a new destination folder, the exact stable version, the certificate thumbprint and the approved RFC 3161 HTTPS timestamp URL. The source packages stay unchanged. The script verifies input hashes, checks signatures and timestamps, and generates a new SHA-256 manifest only for the resulting asset set. A successful run signs the three outer installers. The bundled desktop and worker retain their original signing status.

Run an install, upgrade and rollback smoke test against the signed setups, check the signatures on an independent Windows host, and publish only the signed folder after approval. This branch has no trusted certificate configured. No signature was produced or verified.

The SignPath Foundation offers a free option for eligible projects. Its terms require an OSI-approved project license, a privacy policy, repository controls and distinct signing roles. Relay still needs a maintainer decision on a project-wide license and an authorized application. [SignPath Foundation terms](https://signpath.org/terms)

## Manual checks

Keep native 100% and 200% scaling, Narrator announcements, mounted-VHD low-storage recovery and sleep or power interruption separate from automated fixture results. Use a disposable Windows profile and storage volume. Record origin, architecture, actual outcome and evidence before crediting a manual test.

The branch's Windows CI fixture can create and verify a new 192 MiB VHD, seed a real paused transfer, fill the volume, check that the saved files survive a low-space refusal, then free space and verify the resumed output. It is restricted to a GitHub-hosted runner. Native display scaling, Narrator and physical power-loss coverage are separate checks.

For the cold-interruption gate, use a disposable Windows guest and a fixture server outside that guest. Capture the job and checkpoint progression, then cut guest power through the hypervisor during a transfer. Restart the guest, resume the same isolated job, and compare the output with the fixture digest. Include a second trial during journal publication and retain any unexpected checkpoint or cleanup error. A process kill, including Guardian, does not test the host filesystem's behavior across power loss.
