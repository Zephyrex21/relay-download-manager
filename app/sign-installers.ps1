param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{40}$')][string]$Thumbprint,
    [Parameter(Mandatory)][uri]$TimestampUrl,
    [string]$SignTool = 'signtool.exe'
)
$ErrorActionPreference = 'Stop'
if ($TimestampUrl.Scheme -ne 'https' -or $TimestampUrl.UserInfo) { throw 'Use an HTTPS timestamp service URL.' }
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new destination directory.' }
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$signer = (Get-Command $SignTool -CommandType Application).Source
$certificate = Get-Item -LiteralPath "Cert:\CurrentUser\My\$Thumbprint"
$now = Get-Date
if (!$certificate.HasPrivateKey -or $certificate.NotBefore -gt $now -or $certificate.NotAfter -le $now -or
    '1.3.6.1.5.5.7.3.3' -notin $certificate.EnhancedKeyUsageList.ObjectId) {
    throw 'The certificate must be valid and have an available code-signing private key.'
}
$setups = @('x64', 'x86', 'arm64' | ForEach-Object { "Relay-$Version-$_-Setup.exe" })
$files = $setups + @("Relay-Companion-$Version.zip", "Relay-Companion-$Version-arm64.zip")
$expected = @{}
foreach ($line in Get-Content -LiteralPath (Join-Path $sourcePath 'SHA256SUMS.txt')) {
    $digest, $name = $line -split '\s+', 2
    if ($digest -notmatch '^[a-fA-F0-9]{64}$' -or $name -cnotin $files -or $expected.ContainsKey($name)) {
        throw 'The input manifest must describe exactly the five release files.'
    }
    $expected[$name] = $digest
}
foreach ($name in $files) {
    $original = Join-Path $sourcePath $name
    if ((Get-FileHash -LiteralPath $original).Hash -ine $expected[$name]) { throw "Input digest mismatch: $name" }
}

$destinationPath = [IO.Path]::GetFullPath($Destination)
$staging = New-Item -ItemType Directory -Path ($destinationPath + '.staging-' + [guid]::NewGuid())
foreach ($name in $files) {
    Copy-Item -LiteralPath (Join-Path $sourcePath $name) -Destination $staging.FullName
    $file = Join-Path $staging.FullName $name
    if ((Get-FileHash -LiteralPath $file).Hash -ine $expected[$name]) { throw "Staged digest mismatch: $name" }
    if ($name -cnotin $setups) { continue }
    & $signer sign /s My /sha1 $Thumbprint /fd SHA256 /tr $TimestampUrl.AbsoluteUri /td SHA256 $file
    if ($LASTEXITCODE) { throw "Installer signing failed: $name" }
    & $signer verify /pa /tw $file
    if ($LASTEXITCODE) { throw "Installer timestamp or trust verification failed: $name" }
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ine $Thumbprint -or
        !$signature.TimeStamperCertificate) { throw "Installer signature was not confirmed: $name" }
}
$files | ForEach-Object {
    "$((Get-FileHash -LiteralPath (Join-Path $staging.FullName $_)).Hash)  $_"
} | Set-Content -LiteralPath (Join-Path $staging.FullName 'SHA256SUMS.txt') -Encoding ascii
[IO.Directory]::Move($staging.FullName, $destinationPath)
