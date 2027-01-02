$ErrorActionPreference = 'Stop'
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true') {
    throw 'The mounted storage fixture is limited to a GitHub-hosted CI runner.'
}

$scratch = New-Item -ItemType Directory -Path (Join-Path $env:RUNNER_TEMP ('relay-vhd-' + [guid]::NewGuid()))
$imagePath = Join-Path $scratch.FullName 'recovery.vhdx'
if ($imagePath -notmatch '^[\x20-\x7E]+$') { throw 'Use an ASCII CI scratch path for DiskPart.' }
$commands = Join-Path $scratch.FullName 'attach.txt'
$before = @(Get-Disk | Select-Object -ExpandProperty Number)
@("create vdisk file=`"$imagePath`" maximum=192 type=expandable",
  "select vdisk file=`"$imagePath`"", 'attach vdisk') | Set-Content -LiteralPath $commands -Encoding ascii
try {
    & diskpart.exe /s $commands
    if ($LASTEXITCODE) { throw 'DiskPart failed to attach the fresh VHD.' }
    $image = Get-DiskImage -ImagePath $imagePath
    $disks = @($image | Get-Disk)
    if (!$image.Attached -or $image.ImagePath -ine $imagePath -or $disks.Count -ne 1) {
        throw 'Could not prove the mount belongs to the fixture file.'
    }
    $disk = $disks[0]
    if ($disk.Number -in $before -or $disk.IsBoot -or $disk.IsSystem -or
        $disk.PartitionStyle -ne 'RAW' -or $disk.Size -ne 192MB) {
        throw 'Refusing to initialize any disk other than the newly attached 192 MiB VHD.'
    }
    Initialize-Disk -InputObject $disk -PartitionStyle MBR
    $partition = New-Partition -DiskNumber $disk.Number -UseMaximumSize -AssignDriveLetter
    if ($partition.DiskNumber -ne $disk.Number -or !$partition.DriveLetter) { throw 'Fixture partition not found.' }
    Format-Volume -Partition $partition -FileSystem NTFS -NewFileSystemLabel 'RelayDisposable' -Confirm:$false | Out-Null
    $env:RELAY_DISPOSABLE_VHD_ROOT = "$($partition.DriveLetter):\"
    python app/tests/direct.py --mounted-recovery-root "$env:RELAY_DISPOSABLE_VHD_ROOT"
    if ($LASTEXITCODE) { throw 'Mounted VHD recovery fixture failed.' }
} finally {
    Remove-Item Env:RELAY_DISPOSABLE_VHD_ROOT -ErrorAction SilentlyContinue
    $image = Get-DiskImage -ImagePath $imagePath -ErrorAction SilentlyContinue
    if ($image -and $image.Attached -and $image.ImagePath -ieq $imagePath) {
        Dismount-DiskImage -ImagePath $imagePath
    }
}
