# Apply_Win7_Patch.ps1 - Zero-dependency Windows 7 PowerShell 2.0 in-place patcher
# Converts stock Release 'r' UnityPlayer.dll (33,534,376 B, sha256 8f0affef...) into
# Windows-7-64bit-patched UnityPlayer.dll (33524736 B, sha256 bcd9490b4aa6a48668242207f14740f1b0d006b31059c1b6c20d74e83adb9b18).
param([string]$DllPath = 'UnityPlayer.dll')
$ErrorActionPreference = 'Stop'
$full = [System.IO.Path]::GetFullPath($DllPath)
if (-not [System.IO.File]::Exists($full)) { throw "File not found: $full" }
$fi = New-Object System.IO.FileInfo($full)
if ($fi.Length -eq 33524736) { Write-Host 'UnityPlayer.dll is already patched for Windows 7 64-bit.'; exit 0 }
if ($fi.Length -ne 33534376) { throw "Unexpected UnityPlayer.dll size ($($fi.Length) bytes). Expected 33534376 bytes." }
$sha = New-Object System.Security.Cryptography.SHA256Managed
$fsRead = [System.IO.File]::OpenRead($full)
try { $hashBytes = $sha.ComputeHash($fsRead) } finally { $fsRead.Close() }
$hex = -join ($hashBytes | ForEach-Object { $_.ToString('x2') })
if ($hex -ne '8f0affef8dace3a3362a2dfa8222832aad01df1a014703d532e99b5d38d839ad') { throw "Unexpected SHA-256 ($hex) for UnityPlayer.dll" }
Copy-Item -Force $full "$full.win10.bak"
$fs = [System.IO.File]::Open($full, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite)
try {
  $fs.SetLength(33523712)
  $b = [System.Convert]::FromBase64String('CQ=='); $fs.Position = 318; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('Tg=='); $fs.Position = 345; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('4A=='); $fs.Position = 393; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('LS8='); $fs.Position = 400; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('cNAOAhw='); $fs.Position = 456; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('AAAAAAA='); $fs.Position = 481; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('Lnc3Zml4'); $fs.Position = 896; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('JgM='); $fs.Position = 904; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('0A4C'); $fs.Position = 909; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('BA=='); $fs.Position = 913; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('iP8B'); $fs.Position = 917; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('QA=='); $fs.Position = 932; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('wA=='); $fs.Position = 935; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('7AUKAg=='); $fs.Position = 310824; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('ckuC'); $fs.Position = 9205906; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('OEuC'); $fs.Position = 9205964; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('7gp7'); $fs.Position = 9681174; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('qQp7'); $fs.Position = 9681243; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('WgV7'); $fs.Position = 9682610; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('9gR7'); $fs.Position = 9682710; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('ynxxAQ=='); $fs.Position = 10307418; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('9SFuAQ=='); $fs.Position = 10527271; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('as7z'); $fs.Position = 18544018; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('6kY='); $fs.Position = 27082480; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('wFE='); $fs.Position = 27084312; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('hF4='); $fs.Position = 27085520; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('XA=='); $fs.Position = 27085904; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('qA=='); $fs.Position = 27085952; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('YA=='); $fs.Position = 27086000; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('6kY='); $fs.Position = 31726832; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('wFE='); $fs.Position = 31728664; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('hF4='); $fs.Position = 31729872; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('XA=='); $fs.Position = 31730256; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('qA=='); $fs.Position = 31730304; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('YA=='); $fs.Position = 31730352; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('d2luN2ZpeC5kbGwAAAAAAAAAAAAAAAAAAAAAAAAAAAA='); $fs.Position = 31730490; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('d2luN2ZpeC5kbGwAAAAAAAAAAAAAAAAAAAAAAAAAAAA='); $fs.Position = 31737874; $fs.Write($b, 0, $b.Length)
  $b = [System.Convert]::FromBase64String('d2luN2ZpeC5kbGwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA'); $fs.Position = 31737908; $fs.Write($b, 0, $b.Length)
  $t = [System.Convert]::FromBase64String('mNIOAgAAAAC00g4CAAAAAMrSDgIAAAAA4tIOAgAAAAD40g4CAAAAAA7TDgIAAAAAAAAAAAAAAACY0g4CAAAAALTSDgIAAAAAytIOAgAAAADi0g4CAAAAAPjSDgIAAAAADtMOAgAAAAAAAAAAAAAAAMA95AEAAAAAAAAAADo/5AHAX50B6C/kAQAAAAAAAAAAAkvkAehRnQGYN+QBAAAAAAAAAAA+U+QBmFmdASg75AEAAAAAAAAAAIxT5AEoXZ0BmD7kAQAAAAAAAAAAglTkAZhgnQGAN+QBAAAAAAAAAACwVOQBgFmdASA35AEAAAAAAAAAAE5V5AEgWZ0BAC7kAQAAAAAAAAAAwlbkAQBQnQHgLuQBAAAAAAAAAAAUV+QB4FCdAVA35AEAAAAAAAAAAIRX5AFQWZ0B6DbkAQAAAAAAAAAACFjkAehYnQFwO+QBAAAAAAAAAAA4WOQBcF2dAbg25AEAAAAAAAAAAEJY5AG4WJ0BgC/kAQAAAAAAAAAABFnkAYBRnQHIL+QBAAAAAAAAAABCWeQByFGdAUg75AEAAAAAAAAAALRZ5AFIXZ0BQD7kAQAAAAAAAAAA0lnkAUBgnQEIL+QBAAAAAAAAAAAYW+QBCFGdAeA95AEAAAAAAAAAABJc5AHgX50BCD7kAQAAAAAAAAAANFzkAQhgnQFQPuQBAAAAAAAAAACIXOQBUGCdAYA+5AEAAAAAAAAAALxc5AGAYJ0BoC7kAQAAAAAAAAAAhF3kAaBQnQEwPOQBAAAAAAAAAACoXuQBMF6dAWg+5AEAAAAAAAAAAORe5AFoYJ0BONAOAgAAAAAAAAAAjNIOAgDQDgIAAAAAAAAAAAAAAAAAAAAAAAAAAHdpbjdmaXguZGxsAAAAQWRqdXN0V2luZG93UmVjdEV4Rm9yRHBpAAAAAENyZWF0ZURYR0lGYWN0b3J5MgAAAABEM0QxMU9uMTJDcmVhdGVEZXZpY2UAAABHZXRBZGRySW5mb0V4Q2FuY2VsAAAAUm9HZXRBZ2lsZVJlZmVyZW5jZQAAAFNldFRocmVhZERlc2NyaXB0aW9uAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=='); $fs.Position = 33523712; $fs.Write($t, 0, $t.Length)
} finally { $fs.Close() }
Write-Host 'Successfully patched UnityPlayer.dll for Windows 7 SP1 64-bit!'
