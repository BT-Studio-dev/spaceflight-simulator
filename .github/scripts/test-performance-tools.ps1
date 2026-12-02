$ErrorActionPreference = 'Stop'
try {
    $root = Join-Path $env:RUNNER_TEMP 'sfs-performance-test'
    New-Item -ItemType Directory -Force "$root/Spaceflight Simulator_Data/Saving/Settings" | Out-Null
    New-Item -ItemType Directory -Force "$root/Saving/Settings" | Out-Null
    Copy-Item performance/* $root
    Copy-Item 'SFS_Win7_FPS_Booster.exe' $root
    New-Item -ItemType File -Force "$root/Spaceflight Simulator.exe" | Out-Null
    [IO.File]::WriteAllText("$root/Spaceflight Simulator_Data/boot.config", 'original boot')
    [IO.File]::WriteAllText("$root/Saving/Settings/VideoSettings.txt", 'original root video')
    # The data video file is deliberately absent, to test restoring absence too.
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root/Performance-Tools.ps1" -Mode Low -PrepareOnly
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare backup.' }
    if (-not (Test-Path "$root/SFS-Performance-Backup/data-video.missing")) { throw 'Missing-file marker not created.' }
    # A completed marker alone is not enough: block launch if a backup item is lost.
    $missingItem = "$root/SFS-Performance-Backup/data-video.missing"
    Remove-Item $missingItem
    $ErrorActionPreference = 'Continue'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root/Performance-Tools.ps1" -Mode Low -PrepareOnly 2>&1 | Out-Null
    $brokenExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($brokenExit -eq 0) { throw 'Incomplete backup was accepted for launch.' }
    if ([IO.File]::ReadAllText("$root/Spaceflight Simulator_Data/boot.config") -ne 'original boot') { throw 'Invalid backup check changed game settings.' }
    New-Item -ItemType File -Path $missingItem | Out-Null
    Push-Location $root
    try { & "$root/SFS_Win7_FPS_Booster.exe" --low --windowed --apply-only }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'Booster apply-only failed.' }
    $video = Get-Content "$root/Saving/Settings/VideoSettings.txt" -Raw | ConvertFrom-Json
    if ($video.windowMode -ne 3 -or $video.FXAA -ne $false) { throw 'Low windowed settings not applied.' }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root/Performance-Tools.ps1" -Mode Restore -ConfirmRestore
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    if ([IO.File]::ReadAllText("$root/Spaceflight Simulator_Data/boot.config") -ne 'original boot') { throw 'Boot settings not restored.' }
    if ([IO.File]::ReadAllText("$root/Saving/Settings/VideoSettings.txt") -ne 'original root video') { throw 'Video settings not restored.' }
    if (Test-Path "$root/Spaceflight Simulator_Data/Saving/Settings/VideoSettings.txt") { throw 'Originally absent video settings remained.' }
    if (-not (Test-Path "$root/SFS-Performance-Backup/backup-complete.txt")) { throw 'Backup not preserved.' }
    Write-Host 'Booster profile, backup and restore checks passed.'
    exit 0
} catch {
    Write-Host "::error::Performance test failed: $($_.Exception.Message)"
    exit 1
}
