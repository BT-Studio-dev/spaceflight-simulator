# Read-only checks for a game copied alongside this script. No administrator rights required.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$report = Join-Path $root 'SFS-Diagnostics.txt'
$lines = New-Object System.Collections.ArrayList
function Add-Line([string]$line) { [void]$lines.Add($line); Write-Host $line }
function Get-Sha256([string]$path) {
    $hash = [System.Security.Cryptography.SHA256]::Create()
    $stream = [System.IO.File]::OpenRead($path)
    try { return ([BitConverter]::ToString($hash.ComputeHash($stream))).Replace('-', '').ToLowerInvariant() }
    finally { $stream.Dispose(); $hash.Dispose() }
}
try {
    Add-Line 'SFS startup diagnostics (no files are repaired or deleted)'
    Add-Line ('Game folder: ' + $root)
    Add-Line ('Game folder length: ' + $root.Length)
    Add-Line ('Windows: ' + [Environment]::OSVersion.VersionString)
    Add-Line ('PowerShell version: ' + $PSVersionTable.PSVersion.ToString())
    Add-Line ('PowerShell process: ' + ([IntPtr]::Size * 8) + '-bit')
    Add-Line ''
    Add-Line 'File check (reference hashes are from the 1.6.00.16 release):'
    $files = @(
        @('Spaceflight Simulator.exe', '9b8dae73c80f9a2f2832d9dbc6bb5af5ee97c92fc4cd945ed10b0490d58cf663'),
        @('UnityPlayer.dll', 'bcd9490b4aa6a48668242207f14740f1b0d006b31059c1b6c20d74e83adb9b18'),
        @('win7fix.dll', 'a079956c4f1aec811ac9d4f8c07a7da9f63f77b7ff25f6eab5f4431ae9f60fa4'),
        @('MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll', '3e1ca4f27f0e9d75f3603e5dfe2de0b52a576442723d5050f2387d73aaa2cc39'),
        @('MonoBleedingEdge\EmbedRuntime\MonoPosixHelper.dll', '9bad2985cd9918663a8bb5ee4718aa3ed82d6d66bdec83039b02062c68dbe346'),
        @('Spaceflight Simulator_Data\Managed\mscorlib.dll', 'e559411d73c465ba86d1b6e8043673344ec08fe795a6f3fdb4f57a3d54e6c1e0')
    )
    foreach ($item in $files) {
        $path = Join-Path $root $item[0]
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Add-Line ("MISSING: " + $item[0]); continue }
        try {
            $actual = Get-Sha256 $path
            $status = if ($actual -eq $item[1]) { 'MATCH' } else { 'DIFFERENT' }
            Add-Line ("$status`: " + $item[0] + ' SHA256=' + $actual)
        } catch { Add-Line ('UNREADABLE: ' + $item[0] + ' - ' + $_.Exception.Message) }
    }
    Add-Line ''
    $mono = Join-Path $root 'MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll'
    if ([IntPtr]::Size -ne 8) {
        Add-Line 'Native Mono test: SKIPPED (run the 64-bit PowerShell executable).'
    } elseif (-not (Test-Path -LiteralPath $mono -PathType Leaf)) {
        Add-Line 'Native Mono test: SKIPPED (Mono DLL is missing).'
    } else {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SfsNativeProbe {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    public static extern IntPtr LoadLibraryExW(string name, IntPtr file, uint flags);
    [DllImport("kernel32.dll", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll")]
    public static extern uint SetErrorMode(uint mode);
}
'@
        # The probe is isolated in this PowerShell process. Suppress Windows loader dialogs.
        $old = [SfsNativeProbe]::SetErrorMode(3)
        try {
            $h = [SfsNativeProbe]::LoadLibraryExW($mono, [IntPtr]::Zero, 8)
            $code = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
            if ($h -eq [IntPtr]::Zero) {
                $message = (New-Object ComponentModel.Win32Exception($code)).Message
                Add-Line ("Native Mono test: FAILED (Windows error $code : $message)")
                Add-Line 'A missing dependency can cause this even when the Mono DLL itself is present.'
            } else {
                Add-Line 'Native Mono test: SUCCESS (DLL loaded in PowerShell; Unity startup is not verified).'
                [void][SfsNativeProbe]::FreeLibrary($h)
            }
        } finally { [void][SfsNativeProbe]::SetErrorMode($old) }
    }
    Add-Line ''
    Add-Line 'This report can include your Windows username in the game path. Review it before sharing.'
} catch {
    Add-Line ('Diagnostic error: ' + $_.Exception.ToString())
} finally {
    try { [IO.File]::WriteAllLines($report, [string[]]$lines.ToArray(), [Text.Encoding]::UTF8); Write-Host "Saved report: $report" }
    catch { Write-Host ("Could not write report to game folder: " + $_.Exception.Message) }
}
