param([switch]$Hyperion, [switch]$Arm64, [switch]$Dev, [switch]$RC, [switch]$Stable93, [switch]$RC94, [switch]$Stable94, [string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
if($RC -and (!$Hyperion -or $Dev)){throw 'The release candidate requires Hyperion and its isolated configuration.'}
if($Stable93 -and (!$Hyperion -or $RC -or $Dev)){throw 'Select only the stable 9.3 Hyperion configuration.'}
if($RC94 -and (!$Hyperion -or $RC -or $Stable93 -or $Dev)){throw 'Select only the Relay 9.4 Hyperion release candidate configuration.'}
if($Stable94 -and (!$Hyperion -or $RC -or $Stable93 -or $Dev -or $RC94)){throw 'Select only the Relay 9.4 Hyperion Stable configuration.'}
Push-Location $PSScriptRoot
try {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (!(Test-Path "$framework\csc.exe")) { $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $compiler="$framework\csc.exe"
    $compilerArgs=@()
    $referenceRoot=''
    $wpf="$framework\WPF"
    $browser='Browser'
    $architectures=@('x64','x86')
    if($Arm64){
        $architectures=@('arm64')
        & $Dotnet restore arm64/References.csproj --source https://api.nuget.org/v3/index.json
        if($LASTEXITCODE){throw 'Could not restore .NET Framework 4.8.1 reference assemblies'}
        $references=Get-Content arm64/obj/project.assets.json -Raw | ConvertFrom-Json
        $package=$references.libraries.'Microsoft.NETFramework.ReferenceAssemblies.net481/1.0.3'.path
        $referenceRoot=Join-Path $references.project.restore.packagesPath "$package/build/.NETFramework/v4.8.1"
        $sdk=(& $Dotnet --version).Trim()
        $sdkRoot=Split-Path (Get-Command $Dotnet).Source
        $compiler=(Get-Command $Dotnet).Source
        $compilerArgs=@((Join-Path $sdkRoot "sdk/$sdk/Roslyn/bincore/csc.dll"),'/noconfig','/nostdlib+')
        $compilerArgs+=@('mscorlib','System','System.Core','System.Xml','System.Xml.Linq','System.Configuration') | ForEach-Object {"/r:${referenceRoot}/$_.dll"}
        $wpf=$referenceRoot
    }
    if($Dev -or $Arm64 -or $RC -or $Stable93 -or $RC94 -or $Stable94){
        $browser=if($Arm64){'bin/arm64/Browser'}elseif($Stable94){'bin/stable94/Browser'}elseif($RC94){'bin/rc94/Browser'}elseif($Stable93){'bin/stable93/Browser'}elseif($RC){'bin/rc/Browser'}else{'bin/dev/Browser'}
        $hostName=if($Stable94 -and $Arm64){'com.relaydownloads.companion94arm'}
            elseif($Stable94){'com.relaydownloads.companion94'}
            elseif($Stable93 -and $Arm64){'com.relaydownloads.companion93arm'}
            elseif($Stable93){'com.relaydownloads.companion93'}
            elseif($RC94 -and $Arm64){'com.relaydownloads.companion94rcarm'}
            elseif($RC94){'com.relaydownloads.companion94rc'}
            elseif($RC -and $Arm64){'com.relaydownloads.companion93rcarm'}
            elseif($RC){'com.relaydownloads.companion93rc'}
            elseif($Dev -and $Arm64){'com.relaydownloads.companion94dev6arm'}
            elseif($Dev){'com.relaydownloads.companion94dev6'}else{'com.relaydownloads.companion92arm'}
        New-Item -ItemType Directory -Force -Path $browser | Out-Null
        Copy-Item Browser/* -Destination $browser -Force
        foreach($script in 'worker.js','popup.js'){
            $path=Join-Path $browser $script
            $content=(Get-Content $path -Raw -Encoding utf8).Replace('com.relaydownloads.companion92',$hostName)
            [IO.File]::WriteAllText((Join-Path $PSScriptRoot $path),$content)
        }
        $manifestPath=Join-Path $browser 'manifest.json'
        $manifest=Get-Content $manifestPath -Raw | ConvertFrom-Json
        if($Stable94){
            $manifest.name=if($Arm64){'Relay Companion 2 · ARM64'}else{'Relay Companion 2'}
            $manifest.version='9.4.0.102'
            $manifest.version_name='9.4.0'
        }elseif($Stable93){
            $manifest.name=if($Arm64){'Relay Companion 2 · ARM64'}else{'Relay Companion 2'}
            $manifest.version='9.3.0.102'
            $manifest.version_name='9.3.0'
        }elseif($RC94){
            $manifest.name=if($Arm64){'Relay Companion 2 · 9.4 RC1 ARM64'}else{'Relay Companion 2 · 9.4 RC1'}
            $manifest.version='9.4.0.101'
            $manifest.version_name='9.4.0-rc.1'
        }elseif($RC){
            $manifest.name=if($Arm64){'Relay Companion 2 RC1 · ARM64'}else{'Relay Companion 2 RC1'}
            $manifest.version='9.3.0.101'
            $manifest.version_name='9.3.0-rc.1'
        }elseif($Dev){
            $manifest.name=if($Arm64){'Relay Companion 2 Dev · ARM64'}else{'Relay Companion 2 Dev'}
            $manifest.version='9.4.0.6'
            $manifest.version_name=if($Arm64){'9.4.0-dev.6-arm64'}else{'9.4.0-dev.6'}
        }else{
            $manifest.name='Relay Companion 2 ARM64 Preview'
            $manifest.version='9.2.1.1'
            $manifest.version_name='9.2.1-arm64.1'
        }
        [IO.File]::WriteAllText((Join-Path $PSScriptRoot $manifestPath),($manifest | ConvertTo-Json -Depth 8))
    }
    $refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object {"/r:$wpf\$_.dll"}
    $assemblyPrefix=if($Arm64){"$referenceRoot/"}else{''}
    $assets=@('manifest.json','worker.js','popup.html','popup.js','policy.js','resolver.js','media.js','icon.png','icon-16.png','icon-32.png','icon-128.png') | ForEach-Object {"/resource:$browser/$_,Browser.$_"}
    $topics=[regex]::Matches((Get-Content -Raw -LiteralPath Guide.cs),'(?m)(?:^|@")([a-z]+[0-9]*)\|[a-z-]+\|')
    if($topics.Count -ne 33){throw 'Missing guide topics'}
    foreach($topic in $topics){
        $key=$topic.Groups[1].Value
        $assets+="/resource:Guide\$key.png,Guide.$key.png"
    }
    foreach ($arch in $architectures) {
    $out = if ($arch -eq 'x64') { '.' } else { "bin/$arch" }
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $platformFlags=@()
    if($Arm64){$platformFlags+='ARM64_PREVIEW'}
    if($Dev){$platformFlags+='RELAY_DEV'}
    if($RC){$platformFlags+='RELAY_RC'}
    if($RC94){$platformFlags+='RELAY_RC94'}
    if($Stable93){$platformFlags+='RELAY_STABLE93'}
    if($Stable94){$platformFlags+='RELAY_STABLE94'}
    $setupExtra=@()
    if($platformFlags.Count){$setupExtra+=('/define:'+($platformFlags -join ','))}
    $appExtra=@($setupExtra)
    if ($Hyperion) {
        $file="bin\sample\$arch\Relay.Hyperion.exe"
        if (!(Test-Path -LiteralPath $file)) { throw "Publish the $arch Hyperion sample first." }
        $hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        $identity="bin\sample\$arch\Identity.cs"
        ('internal static class SampleBuild { public const string Hash="'+$hash+'"; }') | Set-Content -LiteralPath $identity -Encoding ascii
        $symbols='/define:'+(($platformFlags+@('HYPERION')) -join ',')
        $appExtra=@($symbols,$identity,'HyperionBridge.cs')
        $compressed="$file.gz"
        $inputWorker=[IO.File]::OpenRead((Join-Path $PSScriptRoot $file))
        try {
            $outputWorker=[IO.File]::Create((Join-Path $PSScriptRoot $compressed))
            try {
                $gzip=[IO.Compression.GZipStream]::new($outputWorker,[IO.Compression.CompressionLevel]::Optimal,$true)
                try { $inputWorker.CopyTo($gzip) } finally { $gzip.Dispose() }
            } finally { $outputWorker.Dispose() }
        } finally { $inputWorker.Dispose() }
        $setupExtra+=@("/resource:$compressed,Relay.sample.gz","/resource:bin\sample\$arch\RuntimeNotices.txt,Relay.runtime-notices")
    }
    & $compiler @compilerArgs /nologo /optimize+ /target:winexe "/platform:$arch" "/out:$out/Relay.exe" /win32icon:Relay.ico /codepage:65001 "/r:${assemblyPrefix}System.Web.Extensions.dll" "/r:${assemblyPrefix}System.Xaml.dll" "/r:${assemblyPrefix}System.Windows.Forms.dll" "/r:${assemblyPrefix}System.Drawing.dll" $refs $assets "/r:${assemblyPrefix}System.IO.Compression.dll" "/r:${assemblyPrefix}System.IO.Compression.FileSystem.dll" @appExtra Release.cs Engine.cs MediaTransfer.cs Rules.cs RulePanel.cs Recovery.cs Desktop.cs BrowserBridge.cs Features.cs Workbench.cs Home.cs Monitor.cs Surface.cs Glyphs.cs Settings.cs Workspace.cs Personalize.cs Panels.cs Guide.cs
    if($LASTEXITCODE){throw 'Compilation failed'}
    & $compiler @compilerArgs @setupExtra /nologo /optimize+ /target:winexe "/platform:$arch" "/out:$out/Relay-Setup.exe" /win32icon:Relay.ico "/resource:$out/Relay.exe,Relay.payload" "/r:${assemblyPrefix}System.Drawing.dll" "/r:${assemblyPrefix}System.Windows.Forms.dll" "/r:${assemblyPrefix}Microsoft.CSharp.dll" Release.cs Setup.cs
    if($LASTEXITCODE){throw 'Installer compilation failed'}
    $version=(Get-Item "$out/Relay.exe").VersionInfo.ProductVersion
    if ($version -cne (Get-Item "$out/Relay-Setup.exe").VersionInfo.ProductVersion) {throw 'Installer version mismatch'}
    $release="bin/releases/$version"
    if(($RC -or $RC94 -or $Stable93 -or $Stable94) -and $Arm64){$release+='-arm64'}
    New-Item -ItemType Directory -Force -Path $release | Out-Null
    foreach ($kind in 'Setup','Standalone') {
        $file=if ($kind -eq 'Setup') { 'Relay-Setup.exe' } else { 'Relay.exe' }
        $name="Relay-$version-$arch-$kind.exe"
        Copy-Item -LiteralPath "$out/$file" -Destination "$release/$name" -Force
        "$((Get-FileHash "$release/$name").Hash)  $name" | Out-File -FilePath "$release/SHA256SUMS.txt" -Append:($arch -eq 'x86' -or $kind -eq 'Standalone') -Encoding ascii
    }
    }
    $extension=if(($RC -or $RC94 -or $Stable93 -or $Stable94) -and $Arm64){"Relay-Companion-$version-arm64.zip"}else{"Relay-Companion-$version.zip"}
    Compress-Archive -Path "$browser/*" -DestinationPath "$release/$extension" -Force
    "$((Get-FileHash "$release/$extension").Hash)  $extension" | Out-File -FilePath "$release/SHA256SUMS.txt" -Append -Encoding ascii
    Write-Host "Packaged Relay $version for $($architectures -join ', ') in $release"
} finally { Pop-Location }
