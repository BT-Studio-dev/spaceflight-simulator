# Smoke test for the experimental SFS NEW WORLD LAN server.
# Starts the server on non-default ports, probes LAN discovery over UDP and
# checks the JSON answer the SFS NEW WORLD client expects.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dir = Join-Path $root 'multiplayer\neworld-lan'
$exe = Join-Path $dir 'NewWorldLanServer.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'NewWorldLanServer.exe was not built.' }

$gamePort = 19806
$discoveryPort = 19807
$serverName = 'CI_LAN'
$out = Join-Path $env:RUNNER_TEMP 'nwlan-out.log'
$err = Join-Path $env:RUNNER_TEMP 'nwlan-err.log'

# No spaces anywhere: Start-Process re-joins the argument list without quoting.
$argumentLine = '--port ' + $gamePort + ' --discoveryport ' + $discoveryPort +
    ' --name ' + $serverName + ' --password= --motd ci_smoke_test --verbose'

$proc = Start-Process -FilePath $exe -WorkingDirectory $dir -PassThru -RedirectStandardOutput $out -RedirectStandardError $err -ArgumentList $argumentLine
$client = $null
try {
    $client = New-Object System.Net.Sockets.UdpClient
    $client.Client.ReceiveTimeout = 500
    $client.EnableBroadcast = $true
    $magic = [Text.Encoding]::UTF8.GetBytes('MPSFS_DISCOVER_V1')
    $endpoint = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Loopback), $discoveryPort

    $json = $null
    for ($i = 0; $i -lt 24 -and -not $json; $i++) {
        Start-Sleep -Milliseconds 250
        if ($proc.HasExited) { break }
        try {
            [void]$client.Send($magic, $magic.Length, $endpoint)
            $remote = New-Object System.Net.IPEndPoint ([System.Net.IPAddress]::Any), 0
            $reply = $client.Receive([ref]$remote)
            $text = [Text.Encoding]::UTF8.GetString($reply).Trim()
            if ($text.StartsWith('{')) { $json = $text }
        } catch { }
    }

    if ($proc.HasExited) { throw ('server exited early with code ' + $proc.ExitCode) }
    if (-not $json) { throw ('no discovery reply on UDP ' + $discoveryPort) }

    Write-Host ('discovery reply: ' + $json)
    $data = $json | ConvertFrom-Json
    if ($data.protocolVersion -ne 1) { throw ('protocolVersion must be 1, got ' + $data.protocolVersion) }
    if ($data.port -ne $gamePort) { throw ('port must be ' + $gamePort + ', got ' + $data.port) }
    if ($data.name -ne $serverName) { throw ('name must be ' + $serverName + ', got ' + $data.name) }
    if ($null -eq $data.maxPlayers) { throw 'maxPlayers missing from discovery reply' }
    if ($null -eq $data.maxRooms) { throw 'maxRooms missing from discovery reply' }
    if ([string]::IsNullOrEmpty($data.version)) { throw 'version missing from discovery reply' }
    if ($data.gameProtocol -ne 6) { throw ('gameProtocol must be 6, got ' + $data.gameProtocol) }

    $bound = Get-NetUDPEndpoint -LocalPort $gamePort -ErrorAction SilentlyContinue
    if (-not $bound) { throw ('nothing is listening on UDP ' + $gamePort) }

    Write-Host 'PASS: server compiled, started, bound both UDP ports and answered LAN discovery.'

    $protocolTest = Join-Path $dir 'LanProtocolTest.exe'
    if (Test-Path -LiteralPath $protocolTest) {
        Write-Host '--- protocol test (join, room, chat, authority, stats) ---'
        $script:protocolOutput = & $protocolTest $gamePort $discoveryPort 2>&1
        $script:protocolCode = $LASTEXITCODE
        $script:protocolOutput | ForEach-Object { Write-Host $_ }
        if ($script:protocolCode -ne 0) { throw ('protocol test failed with exit code ' + $script:protocolCode) }
        Write-Host 'PASS: protocol test.'

        # A background tick that throws every second still lets the checks above
        # pass while starving real clients, so fail loudly on any ERROR line.
        if (Test-Path -LiteralPath $out) {
            $errors = @(Get-Content -LiteralPath $out | Where-Object { $_ -match 'ERROR|tick failed|already been sent' })
            if ($errors.Count -gt 0) {
                $errors | Select-Object -First 4 | ForEach-Object { Write-Host ('::error::server log: ' + $_) }
                throw ('server logged ' + $errors.Count + ' error line(s) during the protocol test')
            }
            Write-Host 'PASS: no error lines in the server log.'
        }
    }
}
catch {
    Write-Host ('::error::smoke test: ' + $_.Exception.Message)
    if ($script:protocolOutput) {
        $script:protocolOutput | Where-Object { "$_" -match 'FAIL|exception' } | Select-Object -First 8 |
            ForEach-Object { Write-Host ('::error::' + $_) }
    }
    if (Test-Path -LiteralPath $out) {
        # Only the interesting lines: the annotation budget is ten per step.
        Get-Content -LiteralPath $out | Where-Object { "$_" -match 'join request|JOIN|LEAVE|CHAT|holding|entered|created room|refused|failed|error|data type|room list|stats' } |
            Select-Object -Last 8 | ForEach-Object { Write-Host ('::error::log: ' + $_) }
    }
    if (Test-Path -LiteralPath $err) {
        Get-Content -LiteralPath $err | Select-Object -Last 12 | ForEach-Object { Write-Host ('::error::stderr: ' + $_) }
    }
    if ($env:GITHUB_STEP_SUMMARY) {
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value '### SFS NEW WORLD LAN server log (tail)'
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value '```'
        if (Test-Path -LiteralPath $out) { Get-Content -LiteralPath $out | Select-Object -Last 150 | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY }
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value '```'
    }
    throw
}
finally {
    if ($client) { $client.Close() }
    if ($proc -and -not $proc.HasExited) { & taskkill.exe /PID $proc.Id /T /F 2>&1 | Out-Null }
}
