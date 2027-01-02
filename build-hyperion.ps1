# Publish the Hyperion worker and offline sample and build the side-by-side developer setups.
param([string]$Dotnet = 'dotnet', [switch]$Arm64, [switch]$Dev, [switch]$RC, [switch]$Stable93, [switch]$RC94, [switch]$Stable94)
$ErrorActionPreference='Stop'
if($RC -and $Dev){throw 'Select either the release candidate or the development build.'}
if($RC94 -and ($RC -or $Stable93 -or $Dev)){throw 'Select only the Relay 9.4 release candidate configuration.'}
if($Stable94 -and ($RC -or $Stable93 -or $Dev -or $RC94)){throw 'Select only the Relay 9.4 Stable configuration.'}
Push-Location $PSScriptRoot
try {
    $architectures=if($Arm64){@('arm64')}else{@('x64','x86')}
    foreach ($arch in $architectures) {
        $output="app/bin/sample/$arch"
        & $Dotnet publish hyperion/Preview -c Release -r "win-$arch" -o $output --source https://api.nuget.org/v3/index.json --disable-build-servers
        if ($LASTEXITCODE) { throw "Failed to publish $arch sample" }
        Copy-Item -LiteralPath 'hyperion/Preview/obj/project.assets.json' -Destination "$output/project.assets.json"
        $assets=Get-Content hyperion/Preview/obj/project.assets.json -Raw | ConvertFrom-Json
        $runtime=$assets.project.frameworks.'net10.0'.downloadDependencies | Where-Object { $_.name -eq "Microsoft.NETCore.App.Runtime.win-$arch" }
        $version=($runtime.version -replace '[\[\] ]','').Split(',')[0]
        $pack=Join-Path $assets.project.restore.packagesPath "microsoft.netcore.app.runtime.win-$arch/$version"
        $files=@("$pack/LICENSE.TXT","$pack/THIRD-PARTY-NOTICES.TXT")
        Get-Content -LiteralPath $files | Set-Content -LiteralPath "$output/RuntimeNotices.txt" -Encoding utf8
    }
    ./app/build.ps1 -Hyperion -Arm64:$Arm64 -Dev:$Dev -RC:$RC -Stable93:$Stable93 -RC94:$RC94 -Stable94:$Stable94 -Dotnet $Dotnet
    if ($LASTEXITCODE) { throw 'Desktop compilation failed' }
} finally { Pop-Location }
