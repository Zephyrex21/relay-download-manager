$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object {"/r:$framework\WPF\$_.dll"}
    $assets=@('manifest.json','worker.js','popup.html','popup.js') | ForEach-Object {"/resource:Browser\$_,Browser.$_"}
    $topics=[regex]::Matches((Get-Content -Raw -LiteralPath Guide.cs),'(?m)(?:^|@")([a-z]+[0-9]*)\|[a-z-]+\|')
    if($topics.Count -ne 33){throw 'Missing guide topics'}
    foreach($topic in $topics){
        $key=$topic.Groups[1].Value
        $assets+="/resource:Guide\$key.png,Guide.$key.png"
    }
    & "$framework\csc.exe" /nologo /optimize+ /target:winexe /platform:x64 /out:Relay.exe /win32icon:Relay.ico /codepage:65001 /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $refs $assets /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Release.cs Engine.cs Recovery.cs Desktop.cs BrowserBridge.cs Features.cs Workbench.cs Home.cs Monitor.cs Surface.cs Glyphs.cs Settings.cs Workspace.cs Personalize.cs Panels.cs Guide.cs
    if($LASTEXITCODE){throw 'Compilation failed'}
    & "$framework\csc.exe" /nologo /optimize+ /target:winexe /platform:x64 /out:Relay-Setup.exe /win32icon:Relay.ico /resource:Relay.exe,Relay.payload /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll Release.cs Setup.cs
    if($LASTEXITCODE){throw 'Installer compilation failed'}
} finally { Pop-Location }
