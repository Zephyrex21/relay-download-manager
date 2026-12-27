$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot 'app'
$source = Join-Path $PSScriptRoot 'website'
$output = Join-Path $PSScriptRoot 'dist'
foreach ($name in @('Relay-Setup.exe','Relay.exe')) {
    if (!(Test-Path (Join-Path $app $name) -PathType Leaf)) {
        throw "Run app/build.ps1 first. Missing $name."
    }
}
New-Item -ItemType Directory -Path $output -Force | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $output -Recurse -Force
$version = (Get-Item (Join-Path $app 'Relay.exe')).VersionInfo.ProductVersion
if ($version -cne (Get-Item (Join-Path $app 'Relay-Setup.exe')).VersionInfo.ProductVersion) {
    throw "The app and installer versions differ."
}
if ($version -in '9.0.0','9.1.0') {
    $downloads = Join-Path $output 'downloads'
    New-Item -ItemType Directory -Path $downloads -Force | Out-Null
    $release = Join-Path $app "bin/releases/$version"
    $names = @("Relay-$version-x64-Setup.exe","Relay-$version-x86-Setup.exe")
    if ($version -eq '9.1.0') { $names += "Relay-Companion-$version.zip" }
    foreach ($name in $names) {
        Copy-Item -LiteralPath (Join-Path $release $name) -Destination $downloads -Force
    }
    Get-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') |
        Where-Object { ($_ -split '\s+',2)[-1] -in $names } |
        Set-Content -LiteralPath (Join-Path $downloads 'SHA256SUMS.txt') -Encoding ascii
    Write-Host "Preview keeps published links. Local verified setup files are in $downloads."
    return
}
if ($version.Contains('-')) {
    Write-Host "Preview keeps published download links. Skipping prerelease $version."
    return
}
$downloads = Join-Path $output 'downloads'
New-Item -ItemType Directory -Path $downloads -Force | Out-Null
$setupName = "Relay-$version-x64-Setup.exe"
$portableName = "Relay-$version-x64-Standalone.exe"
Copy-Item -LiteralPath (Join-Path $app 'Relay-Setup.exe') -Destination (Join-Path $downloads $setupName) -Force
Copy-Item -LiteralPath (Join-Path $app 'Relay.exe') -Destination (Join-Path $downloads $portableName) -Force
$htmlPath = Join-Path $output 'index.html'
$html = Get-Content -Raw -LiteralPath $htmlPath -Encoding utf8
$setup = Get-Item (Join-Path $downloads $setupName)
$portable = Get-Item (Join-Path $downloads $portableName)
$formatSize = { param($file) ($file.Length / 1000000).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + ' MB' }
$setupSize = & $formatSize $setup
$portableSize = & $formatSize $portable
$stableUrl = "https://github.com/Zephyrex21/relay-download-manager/releases/download/v$version/"
if (!$html.Contains("$stableUrl$setupName") -or !$html.Contains("$stableUrl$portableName")) {
    Write-Host "Preview keeps published links until the website lists $version."
    return
}
$html = $html.Replace($stableUrl, 'downloads/')
$html = $html.Replace('13.31 MB', $setupSize).Replace('13.24 MB', $portableSize)
$html = $html.Replace('B9D7FE48409746E3FA75D1276960F39BDA94794DB02B5E1E11AA923CBC804349', (Get-FileHash $setup.FullName).Hash)
$html = $html.Replace('14F2F4E5567862C253B1D552E2B5E9813816EF8B1C72AE450207248652E9F391', (Get-FileHash $portable.FullName).Hash)
Set-Content -LiteralPath $htmlPath -Value $html -Encoding utf8
Write-Host "Website ready in $output"

