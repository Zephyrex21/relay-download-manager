param([switch]$Hyperion)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (!(Test-Path "$framework\csc.exe")) { $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object {"/r:$framework\WPF\$_.dll"}
    $assets=@('manifest.json','worker.js','popup.html','popup.js','icon.png','icon-16.png','icon-32.png','icon-128.png') | ForEach-Object {"/resource:Browser\$_,Browser.$_"}
    $topics=[regex]::Matches((Get-Content -Raw -LiteralPath Guide.cs),'(?m)(?:^|@")([a-z]+[0-9]*)\|[a-z-]+\|')
    if($topics.Count -ne 33){throw 'Missing guide topics'}
    foreach($topic in $topics){
        $key=$topic.Groups[1].Value
        $assets+="/resource:Guide\$key.png,Guide.$key.png"
    }
    foreach ($arch in 'x64','x86') {
    $out = if ($arch -eq 'x64') { '.' } else { 'bin/x86' }
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $appExtra=@()
    $setupExtra=@()
    if ($Hyperion) {
        $file="bin\sample\$arch\Relay.Hyperion.exe"
        if (!(Test-Path -LiteralPath $file)) { throw "Publish the $arch Hyperion sample first." }
        $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        $identity="bin\sample\$arch\Identity.cs"
        ('internal static class SampleBuild { public const string Hash="'+$hash+'"; }') | Set-Content -LiteralPath $identity -Encoding ascii
        $appExtra=@('/define:HYPERION',$identity,'HyperionBridge.cs')
        $compressed="$file.gz"
        $inputWorker=[IO.File]::OpenRead((Join-Path $PSScriptRoot $file))
        try {
            $outputWorker=[IO.File]::Create((Join-Path $PSScriptRoot $compressed))
            try {
                $gzip=[IO.Compression.GZipStream]::new($outputWorker,[IO.Compression.CompressionLevel]::Optimal,$true)
                try { $inputWorker.CopyTo($gzip) } finally { $gzip.Dispose() }
            } finally { $outputWorker.Dispose() }
        } finally { $inputWorker.Dispose() }
        $setupExtra=@("/resource:$compressed,Relay.sample.gz","/resource:bin\sample\$arch\RuntimeNotices.txt,Relay.runtime-notices")
    }
    & "$framework\csc.exe" /nologo /optimize+ /target:winexe "/platform:$arch" "/out:$out/Relay.exe" /win32icon:Relay.ico /codepage:65001 /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $refs $assets /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll @appExtra Release.cs Engine.cs Rules.cs RulePanel.cs Recovery.cs Desktop.cs BrowserBridge.cs Features.cs Workbench.cs Home.cs Monitor.cs Surface.cs Glyphs.cs Settings.cs Workspace.cs Personalize.cs Panels.cs Guide.cs
    if($LASTEXITCODE){throw 'Compilation failed'}
    & "$framework\csc.exe" @setupExtra /nologo /optimize+ /target:winexe "/platform:$arch" "/out:$out/Relay-Setup.exe" /win32icon:Relay.ico "/resource:$out/Relay.exe,Relay.payload" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll Release.cs Setup.cs
    if($LASTEXITCODE){throw 'Installer compilation failed'}
    $version=(Get-Item "$out/Relay.exe").VersionInfo.ProductVersion
    if ($version -cne (Get-Item "$out/Relay-Setup.exe").VersionInfo.ProductVersion) {throw 'Installer version mismatch'}
    $release="bin/releases/$version"
    New-Item -ItemType Directory -Force -Path $release | Out-Null
    foreach ($kind in 'Setup','Standalone') {
        $file=if ($kind -eq 'Setup') { 'Relay-Setup.exe' } else { 'Relay.exe' }
        $name="Relay-$version-$arch-$kind.exe"
        Copy-Item -LiteralPath "$out/$file" -Destination "$release/$name" -Force
        "$((Get-FileHash "$release/$name").Hash)  $name" | Out-File -FilePath "$release/SHA256SUMS.txt" -Append:($arch -eq 'x86' -or $kind -eq 'Standalone') -Encoding ascii
    }
    }
    $extension="Relay-Companion-$version.zip"
    $storeArchive="Relay-Companion-$version-Store.zip"
    Compress-Archive -Path Browser/* -DestinationPath "$release/$extension" -Force
    # The store assigns the production extension ID. Keep the fixed unpacked key out of its upload.
    $store="bin/store-stage/$version"
    New-Item -ItemType Directory -Force -Path $store | Out-Null
    Copy-Item -Path Browser/* -Destination $store -Force
    $manifest=Get-Content -Raw "$store/manifest.json" | ConvertFrom-Json
    $manifest.PSObject.Properties.Remove('key')
    [IO.File]::WriteAllText((Resolve-Path "$store/manifest.json"),($manifest | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    Compress-Archive -Path "$store/*" -DestinationPath "$release/$storeArchive" -Force
    foreach($name in $extension,$storeArchive){
        "$((Get-FileHash "$release/$name").Hash)  $name" | Out-File -FilePath "$release/SHA256SUMS.txt" -Append -Encoding ascii
    }
    Write-Host "Packaged Relay $version for x86 and x64 in $release"
} finally { Pop-Location }
