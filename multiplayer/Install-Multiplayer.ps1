# Optional third-party multiplayer setup. Run from an extracted game folder, not an archive.
[CmdletBinding()]
param([switch]$IncludeServer)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 5) { throw 'Windows PowerShell 5.1 is required.' }
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $root 'Spaceflight Simulator.exe'))) { throw 'Game executable not found next to the multiplayer folder.' }
$mods = Join-Path $root 'Mods'
$server = Join-Path $PSScriptRoot 'server'
$base = 'https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod/releases/download/v0.5.0'
$assets = @(
    @{Name='Multiplayer.dll'; Hash='005861d05eac963d2e2a799e3998c93ec5693d8ae3c7225699b9c947e925b0cd'},
    @{Name='Lidgren.Network.dll'; Hash='25a1cbc64bc75497dc6c67fe8a3246529c762271c68f8ad4c2864f8973e6cfbd'}
)
if ($IncludeServer) {
    if (Test-Path -LiteralPath $server) { throw "Server folder already exists: $server. Move it aside before reinstalling; back up its world first." }
    $assets += @{Name='Server-Windows-x64-SelfContained.zip'; Hash='b9e1faa3ca5749c10fd648fa79d77b9f728c31786261cb1aa54c58f2401a4ce4'}
}
$temp = Join-Path ([IO.Path]::GetTempPath()) ('sfs-multiplayer-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    foreach ($asset in $assets) {
        $file = Join-Path $temp $asset.Name
        Write-Host "Downloading $($asset.Name)..."
        Invoke-WebRequest -UseBasicParsing -Uri "$base/$($asset.Name)" -OutFile $file
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash -ne $asset.Hash) { throw "SHA-256 mismatch: $($asset.Name)" }
    }
    # Refuse to overwrite different existing mods. Do all checks before installing.
    foreach ($asset in $assets | Where-Object { $_.Name -like '*.dll' }) {
        $dest = Join-Path $mods $asset.Name
        if ((Test-Path -LiteralPath $dest) -and ((Get-FileHash -Algorithm SHA256 -LiteralPath $dest).Hash -ne $asset.Hash)) {
            throw "Different existing file: $dest. Back it up and remove it before installing."
        }
    }
    if ($IncludeServer) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $extract = Join-Path $temp 'server'
        New-Item -ItemType Directory -Path $extract | Out-Null
        # Hash-pinned archive, with an additional path traversal check before extraction.
        $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $temp 'Server-Windows-x64-SelfContained.zip'))
        try {
            $prefix = [IO.Path]::GetFullPath($extract).TrimEnd('\') + '\'
            foreach ($entry in $zip.Entries) {
                $destination = [IO.Path]::GetFullPath((Join-Path $extract $entry.FullName))
                if (-not $destination.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe path in server archive.' }
            }
        } finally { $zip.Dispose() }
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $temp 'Server-Windows-x64-SelfContained.zip'), $extract)
        $executables = @(Get-ChildItem -LiteralPath $extract -Filter 'Server.exe' -File -Recurse)
        if ($executables.Count -ne 1) { throw 'Expected exactly one Server.exe in the archive.' }
        # Move the entire containing directory, including any runtime dependencies.
        Move-Item -LiteralPath $executables[0].Directory.FullName -Destination $server
    }
    New-Item -ItemType Directory -Force -Path $mods | Out-Null
    foreach ($asset in $assets | Where-Object { $_.Name -like '*.dll' }) {
        $dest = Join-Path $mods $asset.Name
        if (-not (Test-Path -LiteralPath $dest)) { Copy-Item -LiteralPath (Join-Path $temp $asset.Name) -Destination $dest }
    }
    Write-Host 'Installed pinned multiplayer files. Install UITools separately; see multiplayer/README.md.'
    if ($IncludeServer) { Write-Host 'Host: run multiplayer/Start-Server.ps1 after reading the setup guide.' }
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
