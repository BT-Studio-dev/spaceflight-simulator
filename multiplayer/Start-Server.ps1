# A dedicated host counts as a player only when it also joins from the game.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$serverDir = Join-Path $PSScriptRoot 'server'
$exe = Join-Path $serverDir 'Server.exe'
$config = Join-Path $serverDir 'Multiplayer.cfg'
if (-not (Test-Path -LiteralPath $exe)) { throw 'Server.exe not installed. Run Install-Multiplayer.ps1 -IncludeServer first.' }
if (-not (Test-Path -LiteralPath $config)) {
    $password = Read-Host 'Choose a multiplayer server password (no newlines)'
    if ([string]::IsNullOrWhiteSpace($password) -or $password -match '^\s|[\r\n]') { throw 'A password without leading whitespace is required.' }
    # The upstream server stores and logs this password in plaintext. See README.
    @(
        '# Private four-player server. Back up World before changes.',
        'worldSavePath=./World',
        'port=9806',
        'serverName=SFS Friends',
        'discoveryEnabled=False',
        ('serverPassword=' + $password),
        'adminPassword=',
        'maxConnections=4',
        'blockDuplicatePlayerNames=True',
        'chatMessageCooldown=1',
        'updateRocketsPeriod=20'
    ) | Set-Content -LiteralPath $config -Encoding UTF8
    Write-Host "Created $config. The server password is stored in plaintext."
}
# Do not silently override user settings or bypass the requested four-player cap.
$lines = @(Get-Content -LiteralPath $config | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
$limits = @($lines | Where-Object { $_ -match '^maxConnections=' })
$passwords = @($lines | Where-Object { $_ -match '^serverPassword=' })
if ($limits.Count -ne 1 -or $limits[0] -notmatch '^maxConnections=4$') { throw 'Set exactly one maxConnections=4 in Multiplayer.cfg before starting.' }
if ($passwords.Count -ne 1 -or $passwords[0] -notmatch '^serverPassword=\S') { throw 'Set a non-empty serverPassword in Multiplayer.cfg before starting.' }
Write-Host 'Start the server only on a trusted network with an appropriate UDP firewall rule. The server binds network interfaces, not only Radmin VPN.'
Push-Location $serverDir
try { & $exe; if ($LASTEXITCODE -ne 0) { throw "Server exited with code $LASTEXITCODE" } } finally { Pop-Location }
