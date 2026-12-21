# Publish the Hyperion worker and offline sample and build the side-by-side developer setups.
param([string]$Dotnet = 'dotnet')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    foreach ($arch in 'x64','x86') {
        $output="app/bin/sample/$arch"
        & $Dotnet publish hyperion/Preview -c Release -r "win-$arch" -o $output --source https://api.nuget.org/v3/index.json --disable-build-servers
        if ($LASTEXITCODE) { throw "Failed to publish $arch sample" }
        $assets=Get-Content hyperion/Preview/obj/project.assets.json -Raw | ConvertFrom-Json
        $runtime=$assets.project.frameworks.'net10.0'.downloadDependencies | Where-Object { $_.name -eq "Microsoft.NETCore.App.Runtime.win-$arch" }
        $version=($runtime.version -replace '[\[\] ]','').Split(',')[0]
        $pack=Join-Path $assets.project.restore.packagesPath "microsoft.netcore.app.runtime.win-$arch/$version"
        $files=@("$pack/LICENSE.TXT","$pack/THIRD-PARTY-NOTICES.TXT")
        Get-Content -LiteralPath $files | Set-Content -LiteralPath "$output/RuntimeNotices.txt" -Encoding utf8
    }
    ./app/build.ps1 -Hyperion
    if ($LASTEXITCODE) { throw 'Desktop compilation failed' }
} finally { Pop-Location }
