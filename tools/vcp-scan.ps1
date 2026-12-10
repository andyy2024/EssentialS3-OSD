# Read-only scan: lists every DDC/CI VCP code the monitor answers, with current and max values.
# Usage: powershell -ExecutionPolicy Bypass -File tools\vcp-scan.ps1 [-Out scan.txt]
param([string]$Out)
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VcpScan {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string d; }
  public delegate bool EnumProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EnumProc cb, IntPtr p);
  [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
  [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] a);
  [DllImport("dxva2.dll")] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte c, out uint type, out uint cur, out uint max);
  [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitors(uint n, PM[] a);
}
"@
$hm = New-Object System.Collections.ArrayList
[VcpScan]::EnumDisplayMonitors([IntPtr]::Zero, [IntPtr]::Zero, { param($m,$dc,$r,$p) [void]$hm.Add($m); $true }, [IntPtr]::Zero) | Out-Null
$lines = @()
foreach ($m in $hm) {
  $n = 0; [VcpScan]::GetNumberOfPhysicalMonitorsFromHMONITOR($m, [ref]$n) | Out-Null
  $a = New-Object VcpScan+PM[] $n
  [VcpScan]::GetPhysicalMonitorsFromHMONITOR($m, $n, $a) | Out-Null
  foreach ($pm in $a) {
    for ($c = 0; $c -le 255; $c++) {
      $t=0;$cur=0;$max=0
      if ([VcpScan]::GetVCPFeatureAndVCPFeatureReply($pm.h, [byte]$c, [ref]$t, [ref]$cur, [ref]$max)) {
        $lines += ("0x{0:X2}  cur={1,-6} max={2,-6} type={3}" -f $c, $cur, $max, $(if ($t -eq 0) {'momentary'} else {'set'}))
      }
    }
  }
  [VcpScan]::DestroyPhysicalMonitors($n, $a) | Out-Null
}
if ($Out) { $lines | Set-Content -Encoding utf8 $Out }
$lines
