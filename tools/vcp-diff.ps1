# Snapshot the monitor's DDC/CI values and show what changed since the previous snapshot.
# Use it to map menu settings to VCP codes: change ONE setting in the monitor's menu, then run this.
#   powershell -ExecutionPolicy Bypass -File tools\vcp-diff.ps1 [-Dir snapshots] [-Full]
# The first run (or -Full) scans all 256 codes (~25 s); later runs only read the codes that answered (~5 s).
param(
  [string]$Dir = (Join-Path $env:TEMP 'screenswap-vcp'),
  [switch]$Full
)
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VcpDiff {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string d; }
  public delegate bool EnumProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EnumProc cb, IntPtr p);
  [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
  [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] a);
  [DllImport("dxva2.dll")] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte c, IntPtr t, out uint cur, out uint max);
  [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitors(uint n, PM[] a);
}
"@
New-Item -ItemType Directory -Force $Dir | Out-Null
$latest = Join-Path $Dir 'latest.csv'
$prev = @{}
if ((Test-Path $latest) -and -not $Full) {
  Import-Csv $latest | ForEach-Object { $prev[[int]$_.Code] = $_ }
}
$codes = if ($prev.Count -gt 0) { $prev.Keys | Sort-Object } else { 0..255 }

$hm = New-Object System.Collections.ArrayList
[VcpDiff]::EnumDisplayMonitors([IntPtr]::Zero, [IntPtr]::Zero, { param($m,$dc,$r,$p) [void]$hm.Add($m); $true }, [IntPtr]::Zero) | Out-Null
$now = @{}
foreach ($m in $hm) {
  $n = 0; [VcpDiff]::GetNumberOfPhysicalMonitorsFromHMONITOR($m, [ref]$n) | Out-Null
  $a = New-Object VcpDiff+PM[] $n
  [VcpDiff]::GetPhysicalMonitorsFromHMONITOR($m, $n, $a) | Out-Null
  foreach ($pm in $a) {
    foreach ($c in $codes) {
      for ($try = 0; $try -lt 2; $try++) {
        $cur = 0; $max = 0
        if ([VcpDiff]::GetVCPFeatureAndVCPFeatureReply($pm.h, [byte]$c, [IntPtr]::Zero, [ref]$cur, [ref]$max)) {
          $now[$c] = [pscustomobject]@{ Code = $c; Hex = ('0x{0:X2}' -f $c); Cur = $cur; Max = $max }
          break
        }
        Start-Sleep -Milliseconds 40
      }
    }
    if ($now.Count -gt 0) { break }
  }
  [VcpDiff]::DestroyPhysicalMonitors($n, $a) | Out-Null
  if ($now.Count -gt 0) { break }
}

if ($now.Count -eq 0) { Write-Output 'The monitor did not answer (is it showing the other PC, or is its menu open?)'; exit 1 }

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$rows = $now.Values | Sort-Object Code
$rows | Export-Csv -NoTypeInformation (Join-Path $Dir "snap-$stamp.csv")
if (-not (Test-Path (Join-Path $Dir 'baseline.csv'))) { $rows | Export-Csv -NoTypeInformation (Join-Path $Dir 'baseline.csv') }

if ($prev.Count -eq 0) {
  Write-Output ("Baseline saved: {0} codes answered." -f $rows.Count)
} else {
  $changes = @()
  foreach ($c in $codes) {
    $p = $prev[$c]; $q = $now[$c]
    if ($null -eq $q) { $changes += ('{0}  {1} -> (no answer)' -f $p.Hex, $p.Cur); continue }
    if ([string]$p.Cur -ne [string]$q.Cur -or [string]$p.Max -ne [string]$q.Max) {
      $changes += ('{0}  {1} -> {2}   (max {3})' -f $q.Hex, $p.Cur, $q.Cur, $q.Max)
    }
  }
  if ($changes.Count -eq 0) { Write-Output 'No changes since the last snapshot.' } else { $changes }
}
# Keep the codes list from the full scan; only values are refreshed.
$merged = foreach ($c in $codes) { if ($now.ContainsKey($c)) { $now[$c] } elseif ($prev.ContainsKey($c)) { $prev[$c] } }
$merged | Export-Csv -NoTypeInformation $latest
