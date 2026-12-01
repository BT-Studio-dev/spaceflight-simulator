# Optional launcher profiles for SFS 1.6. No administrator rights required.
[CmdletBinding()]
param(
    [ValidateSet('Low', 'UltraLow', 'Auto', 'Restore')][string]$Mode = 'Low',
    [switch]$PrepareOnly,
    [switch]$ConfirmRestore
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root 'Spaceflight Simulator.exe'
$booster = Join-Path $root 'SFS_Win7_FPS_Booster.exe'
$backup = Join-Path $root 'SFS-Performance-Backup'
$records = @(
    @{ Source = 'Spaceflight Simulator_Data\boot.config'; Saved = 'boot.config'; Marker = 'boot.missing' },
    @{ Source = 'Spaceflight Simulator_Data\Saving\Settings\VideoSettings.txt'; Saved = 'data-video.txt'; Marker = 'data-video.missing' },
    @{ Source = 'Saving\Settings\VideoSettings.txt'; Saved = 'root-video.txt'; Marker = 'root-video.missing' }
)
if (-not (Test-Path -LiteralPath $exe -PathType Leaf) -or -not (Test-Path -LiteralPath $booster -PathType Leaf)) {
    throw 'These tools must be in the game folder, next to both game EXE and booster EXE.'
}
if (@(Get-Process -Name 'Spaceflight Simulator' -ErrorAction SilentlyContinue).Count -gt 0 -or
    @(Get-Process -Name 'SFS_Win7_FPS_Booster' -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Close the game and booster before changing or restoring settings.'
}
if ($Mode -eq 'Restore') {
    if (-not (Test-Path -LiteralPath (Join-Path $backup 'backup-complete.txt') -PathType Leaf)) { throw 'No complete performance backup found. Nothing was changed.' }
    foreach ($entry in $records) {
        $saved = Join-Path $backup $entry.Saved
        $missing = Join-Path $backup $entry.Marker
        if ((Test-Path -LiteralPath $saved -PathType Leaf) -eq (Test-Path -LiteralPath $missing -PathType Leaf)) {
            throw 'Backup is incomplete or inconsistent. Nothing was restored.'
        }
    }
    Write-Host 'Restore replaces the three saved settings files with their original copies.'
    Write-Host 'Changes you made to those settings after the backup will be lost.'
    if (-not $ConfirmRestore -and (Read-Host 'Type RESTORE to continue') -cne 'RESTORE') { Write-Host 'Cancelled.'; exit 0 }
    foreach ($entry in $records) {
        $target = Join-Path $root $entry.Source
        $saved = Join-Path $backup $entry.Saved
        if (Test-Path -LiteralPath $saved -PathType Leaf) {
            $dir = Split-Path -Parent $target
            New-Item -ItemType Directory -Path $dir -Force | Out-Null
            Copy-Item -LiteralPath $saved -Destination $target -Force
        } elseif (Test-Path -LiteralPath $target -PathType Leaf) {
            Remove-Item -LiteralPath $target -Force
        }
    }
    Write-Host 'Original settings restored. The backup remains in SFS-Performance-Backup.'
    exit 0
}
if (-not (Test-Path -LiteralPath $backup)) {
    New-Item -ItemType Directory -Path $backup | Out-Null
    try {
        foreach ($entry in $records) {
            $source = Join-Path $root $entry.Source
            if (Test-Path -LiteralPath $source -PathType Leaf) {
                Copy-Item -LiteralPath $source -Destination (Join-Path $backup $entry.Saved)
            } else {
                New-Item -ItemType File -Path (Join-Path $backup $entry.Marker) | Out-Null
            }
        }
        [IO.File]::WriteAllText((Join-Path $backup 'backup-complete.txt'), 'Performance tools backup. Do not edit or delete while needed.')
    } catch {
        Write-Host 'Backup creation failed. Fix or remove the incomplete SFS-Performance-Backup folder before trying again.'
        throw
    }
} elseif (-not (Test-Path -LiteralPath (Join-Path $backup 'backup-complete.txt') -PathType Leaf)) {
    throw 'Backup folder exists but is incomplete. Nothing was changed.'
}
Write-Host 'Original graphics and boot settings are backed up in SFS-Performance-Backup.'
if ($PrepareOnly) { exit 0 }
Write-Host 'The launcher changes graphics and Unity worker settings. FPS, CPU and RAM results vary.'
Push-Location $root
try {
    if ($Mode -eq 'Low') { & $booster --low --windowed }
    elseif ($Mode -eq 'UltraLow') { & $booster --ultra-low --windowed }
    else { & $booster }
    if ($LASTEXITCODE -ne 0) { throw "The game launcher exited with code $LASTEXITCODE." }
} finally { Pop-Location }
