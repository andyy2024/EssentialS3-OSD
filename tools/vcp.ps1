# Read or write one DDC/CI VCP code on the first monitor that answers.
#   powershell -ExecutionPolicy Bypass -File tools\vcp.ps1 -Code 0x10            # read brightness
#   powershell -ExecutionPolicy Bypass -File tools\vcp.ps1 -Code 0x10 -Value 40  # set brightness
param(
  [Parameter(Mandatory = $true)] [string]$Code,
  [int]$Value = -1
)
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class Vcp {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string d; }
  public delegate bool EnumProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, EnumProc cb, IntPtr p);
  [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
  [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] a);
  [DllImport("dxva2.dll")] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte c, IntPtr type, out uint cur, out uint max);
  [DllImport("dxva2.dll")] public static extern bool SetVCPFeature(IntPtr h, byte c, uint v);
  [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitors(uint n, PM[] a);
}
"@
$c = if ($Code -match '^0x') { [Convert]::ToByte($Code.Substring(2), 16) } else { [byte]$Code }
$hm = New-Object System.Collections.ArrayList
[Vcp]::EnumDisplayMonitors([IntPtr]::Zero, [IntPtr]::Zero, { param($m,$dc,$r,$p) [void]$hm.Add($m); $true }, [IntPtr]::Zero) | Out-Null
foreach ($m in $hm) {
  $n = 0; [Vcp]::GetNumberOfPhysicalMonitorsFromHMONITOR($m, [ref]$n) | Out-Null
  $a = New-Object Vcp+PM[] $n
  [Vcp]::GetPhysicalMonitorsFromHMONITOR($m, $n, $a) | Out-Null
  try {
    foreach ($pm in $a) {
      $cur = 0; $max = 0
      if (-not [Vcp]::GetVCPFeatureAndVCPFeatureReply($pm.h, $c, [IntPtr]::Zero, [ref]$cur, [ref]$max)) { continue }
      "0x{0:X2} before: {1} (max {2})" -f $c, $cur, $max
      if ($Value -ge 0) {
        if ([Vcp]::SetVCPFeature($pm.h, $c, [uint32]$Value)) { "sent $Value" } else { "monitor rejected the write" }
        Start-Sleep -Milliseconds 800
        if ([Vcp]::GetVCPFeatureAndVCPFeatureReply($pm.h, $c, [IntPtr]::Zero, [ref]$cur, [ref]$max)) { "0x{0:X2} after:  {1}" -f $c, $cur }
      }
      return
    }
  } finally { [Vcp]::DestroyPhysicalMonitors($n, $a) | Out-Null }
}
"No monitor answered code $Code"
