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
$downloads = Join-Path $output 'downloads'
New-Item -ItemType Directory -Path $downloads -Force | Out-Null
Copy-Item -Path (Join-Path $app 'Relay-Setup.exe'),(Join-Path $app 'Relay.exe') -Destination $downloads -Force
$htmlPath = Join-Path $output 'index.html'
$html = Get-Content -Raw -LiteralPath $htmlPath -Encoding utf8
$setup = Get-Item (Join-Path $downloads 'Relay-Setup.exe')
$portable = Get-Item (Join-Path $downloads 'Relay.exe')
$formatSize = { param($file) ($file.Length / 1000000).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + ' MB' }
$setupSize = & $formatSize $setup
$portableSize = & $formatSize $portable
$html = $html.Replace('13.31 MB', $setupSize).Replace('13.24 MB', $portableSize)
$html = $html.Replace('D5856490C5E86010F059EAE9DD6B9D022B2069770F728B3B757C84032D4B23E3', (Get-FileHash $setup.FullName).Hash)
$html = $html.Replace('88EA82A30A4AD62594B3418194093487992E474A46EEC141C68C00B76DC853B2', (Get-FileHash $portable.FullName).Hash)
Set-Content -LiteralPath $htmlPath -Value $html -Encoding utf8
Write-Host "Website ready in $output"
