# Works with Windows PowerShell 2 on Windows 7 SP1. Does not change firewall rules.
[CmdletBinding()]
param([switch]$PrepareOnly, [string]$TestPassword = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$serverDir = Join-Path $root 'SFS_Multiplayer_Server'
$serverExe = Join-Path $serverDir 'Server.exe'
$config = Join-Path $serverDir 'Multiplayer.cfg'
if (-not (Test-Path -LiteralPath $serverExe -PathType Leaf)) { throw 'Server.exe is missing from SFS_Multiplayer_Server.' }
if (-not (Test-Path -LiteralPath $config -PathType Leaf)) {
    Write-Host 'First-time setup: choose a NEW server password, 8-64 letters or numbers.'
    Write-Host 'It will be stored in plaintext and may be shown in server logs.'
    if ($PrepareOnly -and $TestPassword) {
        $password = $TestPassword
    } else {
        $secure = Read-Host 'Server password' -AsSecureString
        $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
        try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
    }
    if ($password -notmatch '^[A-Za-z0-9]{8,64}$') { throw 'Password must contain 8-64 letters or numbers; no file was written.' }
    $content = [string[]]@(
        '# Four players maximum, including the host when connected.',
        '# This file contains a plaintext password. Do not share it.',
        'worldSavePath=./World',
        'port=9806',
        'serverName=SFS Friends',
        'discoveryEnabled=False',
        ('serverPassword=' + $password),
        'adminPassword=',
        'maxConnections=4',
        'blockDuplicatePlayerNames=True',
        'chatMessageCooldown=3',
        'updateRocketsPeriod=20'
    )
    [IO.File]::WriteAllLines($config, $content, [Text.Encoding]::ASCII)
    Write-Host 'Saved Multiplayer.cfg. Share the password privately, never share server logs.'
}
# Fail closed rather than silently changing existing config or weakening the four-player limit.
$lines = @(Get-Content -LiteralPath $config | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
$limits = @($lines | Where-Object { $_ -match '^maxConnections=' })
$passwords = @($lines | Where-Object { $_ -match '^serverPassword=' })
if ($limits.Count -ne 1 -or $limits[0] -notmatch '^maxConnections=4$') { throw 'Multiplayer.cfg must contain exactly one maxConnections=4.' }
if ($passwords.Count -ne 1 -or $passwords[0] -notmatch '^serverPassword=[A-Za-z0-9]{8,64}$') { throw 'Multiplayer.cfg must contain one 8-64 letter-or-number serverPassword.' }
if ($PrepareOnly) { Write-Host 'Configuration is valid.'; exit 0 }
Write-Host 'Use a Windows Firewall rule restricted to trusted VPN peers; do not forward the port on your router.'
Write-Host 'Server uses UDP 9806 by default. Its output can contain your password.'
Push-Location $serverDir
try { & $serverExe; if ($LASTEXITCODE -ne 0) { throw "Server exited with code $LASTEXITCODE." } }
finally { Pop-Location }
