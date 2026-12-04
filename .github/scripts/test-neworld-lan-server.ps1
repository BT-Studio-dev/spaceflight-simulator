# Smoke test for the experimental SFS NEW WORLD LAN server.
# Starts the server on non-default ports, probes LAN discovery over UDP and
# checks the JSON answer the SFS NEW WORLD client expects.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dir = Join-Path $root 'multiplayer/neworld-lan'
$exe = Join-Path $dir 'NewWorldLanServer.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'NewWorldLanServer.exe was not built.' }

$gamePort = 19806
$discoveryPort = 19807
$out = Join-Path $env:RUNNER_TEMP 'nwlan-out.log'
$err = Join-Path $env:RUNNER_TEMP 'nwlan-err.log'

$proc = Start-Process -FilePath $exe -WorkingDirectory $dir -PassThru `
    -RedirectStandardOutput $out -RedirectStandardError $err `
    -ArgumentList @('--port', "$gamePort", '--discoveryport', "$discoveryPort", '--name', 'CI LAN', '--password', '')
try {
    # Wait for the discovery socket to answer.
    $client = New-Object System.Net.Sockets.UdpClient
    $client.Client.ReceiveTimeout = 500
    $client.EnableBroadcast = $true
    $magic = [Text.Encoding]::UTF8.GetBytes('MPSFS_DISCOVER_V1')
    $endpoint = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, $discoveryPort)

    $json = $null
    for ($i = 0; $i -lt 20 -and -not $json; $i++) {
        Start-Sleep -Milliseconds 250
        if ($proc.HasExited) { break }
        try {
            [void]$client.Send($magic, $magic.Length, $endpoint)
            $remote = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
            $reply = $client.Receive([ref]$remote)
            $text = [Text.Encoding]::UTF8.GetString($reply).Trim()
            if ($text.StartsWith('{')) { $json = $text }
        } catch { }
    }
    $client.Close()

    if ($proc.HasExited) {
        Write-Host '--- stdout ---'; if (Test-Path $out) { Get-Content $out }
        Write-Host '--- stderr ---'; if (Test-Path $err) { Get-Content $err }
        throw "Server exited early with code $($proc.ExitCode)."
    }
    if (-not $json) {
        Write-Host '--- stdout ---'; if (Test-Path $out) { Get-Content $out }
        throw 'No discovery reply on UDP ' + $discoveryPort + '.'
    }

    Write-Host ('Discovery reply: ' + $json)
    $data = $json | ConvertFrom-Json
    if ($data.protocolVersion -ne 1) { throw 'protocolVersion must be 1.' }
    if ($data.port -ne $gamePort) { throw "port must be $gamePort, got $($data.port)." }
    if ($data.name -ne 'CI LAN') { throw "name mismatch: $($data.name)." }
    if ($null -eq $data.maxPlayers) { throw 'maxPlayers missing.' }
    if ($null -eq $data.version) { throw 'version missing.' }

    # The game socket must be bound as well.
    $bound = Get-NetUDPEndpoint -LocalPort $gamePort -ErrorAction SilentlyContinue
    if (-not $bound) { throw "Nothing is listening on UDP $gamePort." }

    Write-Host 'SFS NEW WORLD LAN server compiled, started, bound UDP and answered discovery.'
}
finally {
    if (-not $proc.HasExited) { & taskkill.exe /PID $proc.Id /T /F 2>&1 | Out-Null }
}
