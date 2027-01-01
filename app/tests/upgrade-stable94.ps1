param([Parameter(Mandatory)][ValidateSet('x64','x86','arm64')][string]$Architecture)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Reflection.Metadata

$expected=@{
    x64='EF0E0064D3554C77B3DEEC4DE63EF45662A3623C243B84833BD1AA3F8291E0BD'
    x86='8C0E5DCAC05018E63E1DF866A4C46C57BF6394676629BB8569D7D74BD2235E02'
    arm64='996486E77E5B7BDD031D93540A3202AE4F9EEC822E91BBFBA8E29FECBCFE9496'
}
$fixture=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('relay-upgrade-94-'+[guid]::NewGuid()))
$previous=Join-Path $fixture.FullName 'Relay-Setup.exe'
$origin='https://github.com/Zephyrex21/relay-download-manager/releases/download'
Invoke-WebRequest "$origin/v9.4.0/Relay-9.4.0-$Architecture-Setup.exe" -OutFile $previous
if((Get-FileHash -LiteralPath $previous).Hash -cne $expected[$Architecture]) { throw 'Published setup hash mismatch' }

$pe=[System.Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($previous))
try {
    $metadata=[System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    $section=$pe.GetSectionData($pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress)
    foreach($handle in $metadata.ManifestResources) {
        $resource=$metadata.GetManifestResource($handle)
        $name=$metadata.GetString($resource.Name)
        if($name -notin 'Relay.payload','Relay.sample.gz') { continue }
        $offset=[int]$resource.Offset
        $reader=$section.GetReader($offset,$section.Length-$offset)
        $bytes=$reader.ReadBytes($reader.ReadInt32())
        if($name -eq 'Relay.payload') {
            [IO.File]::WriteAllBytes((Join-Path $fixture.FullName 'Relay.exe'),$bytes)
        } else {
            $input=[IO.MemoryStream]::new($bytes,$false)
            $gzip=[IO.Compression.GZipStream]::new($input,[IO.Compression.CompressionMode]::Decompress)
            $output=[IO.File]::Create((Join-Path $fixture.FullName 'Relay.Hyperion.exe'))
            try { $gzip.CopyTo($output) } finally { $output.Dispose(); $gzip.Dispose() }
        }
    }
} finally { $pe.Dispose() }

if(!(Test-Path (Join-Path $fixture.FullName 'Relay.exe')) -or
   !(Test-Path (Join-Path $fixture.FullName 'Relay.Hyperion.exe'))) { throw 'Published setup payload missing' }
$release=if($Architecture -eq 'arm64') { '9.4.1-arm64' } else { '9.4.1' }
$setup=Join-Path $PSScriptRoot "../bin/releases/$release/Relay-9.4.1-$Architecture-Setup.exe"
$process=Start-Process -FilePath $setup -ArgumentList @('/test',('"{0}"' -f $fixture.FullName)) -WindowStyle Hidden -Wait -PassThru
if($process.ExitCode -ne 0) { throw "Published 9.4.0 upgrade failed for $Architecture (exit $($process.ExitCode))" }
Write-Output "PASS published 9.4.0 upgrade, reinstall, shortcut check and uninstall on $Architecture"
