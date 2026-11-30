$ErrorActionPreference = 'Stop'
$root = Join-Path $env:RUNNER_TEMP 'sfs-multiplayer-test'
if (Test-Path $root) { Remove-Item -Force -Recurse $root }
New-Item -ItemType Directory -Path $root | Out-Null
Copy-Item -Recurse 'multiplayer' (Join-Path $root 'multiplayer')
New-Item -ItemType File -Path (Join-Path $root 'Spaceflight Simulator.exe') | Out-Null
$setup = Join-Path $root 'multiplayer'

# Check both scripts with the Windows PowerShell 5.1 parser before running them.
foreach ($name in @('Install-Multiplayer.ps1', 'Start-Server.ps1')) {
    $tokens = $null; $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $setup $name), [ref]$tokens, [ref]$errors) | Out-Null
    if ($errors.Count) { throw "PowerShell parse failed: $name $($errors -join ', ')" }
}

# Download pinned upstream files, verify their checksums, and extract the real server.
& (Join-Path $setup 'Install-Multiplayer.ps1') -IncludeServer
foreach ($file in @('Mods/Multiplayer.dll', 'Mods/Lidgren.Network.dll', 'multiplayer/server/Server.exe')) {
    if (-not (Test-Path (Join-Path $root $file))) { throw "Missing installed file $file" }
}
$server = Join-Path $setup 'server'
$config = Join-Path $server 'Multiplayer.cfg'
@('worldSavePath=./World', 'port=9806', 'serverName=CI Test', 'discoveryEnabled=False',
  'serverPassword=ci-test-only', 'adminPassword=', 'maxConnections=3',
  'blockDuplicatePlayerNames=True', 'chatMessageCooldown=1', 'updateRocketsPeriod=20') |
  Set-Content -LiteralPath $config -Encoding UTF8

# A three-player setting must be refused by the four-player launcher.
$rejected = $false
try { & (Join-Path $setup 'Start-Server.ps1') } catch { $rejected = $_.Exception.Message -like '*maxConnections=4*' }
if (-not $rejected) { throw 'The launcher did not reject an invalid player limit.' }
(Get-Content $config) -replace '^maxConnections=3$', 'maxConnections=4' | Set-Content -LiteralPath $config -Encoding UTF8

# Start the server through the wrapper, then confirm that it binds UDP.
$out = Join-Path $root 'server-out.log'
$err = Join-Path $root 'server-err.log'
$launcher = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + (Join-Path $setup 'Start-Server.ps1') + '"')) -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
try {
    $listening = $false
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 1
        $launcher.Refresh()
        if ($launcher.HasExited) { break }
        if (Get-NetUDPEndpoint -LocalPort 9806 -ErrorAction SilentlyContinue) { $listening = $true; break }
    }
    if (-not $listening) {
        Write-Host 'Server output:'; if (Test-Path $out) { Get-Content $out }
        Write-Host 'Server error:'; if (Test-Path $err) { Get-Content $err }
        throw 'Server did not begin listening on UDP port 9806.'
    }
    Write-Host 'Installer, player-cap validation, and dedicated server UDP startup passed.'
} finally {
    if (-not $launcher.HasExited) { & taskkill.exe /PID $launcher.Id /T /F 2>&1 | Out-Null }
}
