# Adds one solid RGB texture to an independent SFS 1.6 custom texture pack.
# Close the game before running; run this script from the game root.
[CmdletBinding()]
param([string]$Hex = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not (Test-Path -LiteralPath (Join-Path $root 'Spaceflight Simulator.exe') -PathType Leaf)) {
    throw 'Put Add-Custom-Color.ps1 in your game folder, next to Spaceflight Simulator.exe.'
}
if (-not $Hex) { $Hex = Read-Host 'Enter a 6-digit RGB color (example FF8800)' }
$Hex = $Hex.Trim().TrimStart('#').ToUpperInvariant()
if ($Hex -notmatch '^[0-9A-F]{6}$') { throw 'Color must be exactly six hexadecimal digits, for example FF8800.' }
$base = 'UserColor_' + $Hex
$pack = Join-Path $root 'Mods\Custom_Assets\Texture Packs\My Custom Colors'
$defs = Join-Path $pack 'Color Textures'
$imgs = Join-Path $pack 'Textures'
$def = Join-Path $defs ($base + '.txt')
$img = Join-Path $imgs ($base + '.png')
if ((Test-Path -LiteralPath $def) -or (Test-Path -LiteralPath $img)) {
    throw 'That color already exists (or was partially created). No files were overwritten.'
}
New-Item -ItemType Directory -Force -Path $defs, $imgs | Out-Null
$info = Join-Path $pack 'pack_info.txt'
if (-not (Test-Path -LiteralPath $info)) {
    $infoText = '{"DisplayName":"My Custom Colors","Version":"1.0","Description":"User generated RGB colors","Author":"Player","ShowIcon":false,"Icon":null,"name":"","hideFlags":0}'
    [IO.File]::WriteAllText($info, $infoText, [Text.Encoding]::UTF8)
}
# The definition follows the game's provided Color_White texture example.
$json = @"
{
  "colorTex": {
    "textures": [{"texture": "$base.png", "ideal": 0.0}],
    "border_Bottom": {"uvSize": 0.0, "sizeMode": 0, "size": 0.5},
    "border_Top": {"uvSize": 0.0, "sizeMode": 0, "size": 0.5},
    "center": {"mode": 0, "sizeMode": 0, "size": 0.5, "logoHeightPercent": 0.5, "scaleLogoToFit": false},
    "fixedWidth": false, "fixedWidthValue": 1.0, "flipToLight_X": false,
    "flipToLight_Y": false, "metalTexture": false, "icon": null
  },
  "tags": ["tank", "cone", "fairing"],
  "pack_Redstone_Atlas": false, "multiple": false, "segments": [],
  "name": "$base", "hideFlags": 0
}
"@
Add-Type -AssemblyName System.Drawing
$r = [Convert]::ToInt32($Hex.Substring(0,2),16)
$g = [Convert]::ToInt32($Hex.Substring(2,2),16)
$b = [Convert]::ToInt32($Hex.Substring(4,2),16)
$bitmap = New-Object System.Drawing.Bitmap 50,50
try {
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try { $graphics.Clear([Drawing.Color]::FromArgb(255,$r,$g,$b)) }
    finally { $graphics.Dispose() }
    $bitmap.Save($img, [Drawing.Imaging.ImageFormat]::Png)
} finally { $bitmap.Dispose() }
try { [IO.File]::WriteAllText($def, $json, [Text.Encoding]::UTF8) }
catch { Remove-Item -LiteralPath $img -Force; throw }
Write-Host "Added $base. Restart the game and look in the custom texture packs."
Write-Host 'All multiplayer players need the same custom color pack. Its in-game behavior is not yet verified.'
