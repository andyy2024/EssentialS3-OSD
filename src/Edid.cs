using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ScreenSwap
{
    /// <summary>
    /// Finds out which HDMI port of the monitor this PC is plugged into. Each HDMI port hands out its own copy of
    /// the monitor's identification data (EDID), which contains the port's CEC "physical address": 1.0.0.0 is
    /// HDMI 1, 2.0.0.0 is HDMI 2. Unlike the DDC/CI input code, it doesn't depend on which PC is on screen.
    /// </summary>
    static class Edid
    {
        const int DisplayDeviceActive = 0x1;
        const uint GetDeviceInterfaceName = 0x1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE info, uint flags);

        /// <summary>HDMI port number of the first connected monitor that reports one, or -1.</summary>
        public static int HdmiPort()
        {
            for (uint a = 0; ; a++)
            {
                var adapter = NewDevice();
                if (!EnumDisplayDevices(null, a, ref adapter, 0)) return -1;
                for (uint m = 0; ; m++)
                {
                    var monitor = NewDevice();
                    if (!EnumDisplayDevices(adapter.DeviceName, m, ref monitor, GetDeviceInterfaceName)) break;
                    if ((monitor.StateFlags & DisplayDeviceActive) == 0) continue;
                    int port = PortFromEdid(ReadEdid(monitor.DeviceID));
                    if (port > 0) return port;
                }
            }
        }

        static DISPLAY_DEVICE NewDevice()
        {
            var d = new DISPLAY_DEVICE();
            d.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            return d;
        }

        /// <summary>Reads the EDID Windows stored for a device like \\?\DISPLAY#SAM78C8#4&amp;1892...#{guid}.</summary>
        static byte[] ReadEdid(string interfaceName)
        {
            var parts = (interfaceName ?? "").Split('#');
            if (parts.Length < 3) return null;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + parts[1] + @"\" + parts[2] + @"\Device Parameters"))
                    return key == null ? null : key.GetValue("EDID") as byte[];
            }
            catch (Exception) { return null; }
        }

        /// <summary>Extracts the port from the HDMI vendor block of the EDID's CTA-861 extension, or -1.</summary>
        public static int PortFromEdid(byte[] edid)
        {
            if (edid == null) return -1;
            for (int ext = 128; ext + 128 <= edid.Length; ext += 128)
            {
                if (edid[ext] != 0x02) continue; // not a CTA-861 extension
                int end = ext + Math.Min((int)edid[ext + 2], 127);
                for (int i = ext + 4; i < end; i += 1 + (edid[i] & 0x1F))
                {
                    int tag = edid[i] >> 5, length = edid[i] & 0x1F;
                    if (tag != 3 || length < 5 || i + length >= end) continue;
                    if (edid[i + 1] != 0x03 || edid[i + 2] != 0x0C || edid[i + 3] != 0x00) continue; // HDMI vendor ID
                    // Anything but N.0.0.0 means a receiver or splitter sits in between: the port is unknown.
                    if ((edid[i + 4] & 0x0F) != 0 || edid[i + 5] != 0) return -1;
                    int port = edid[i + 4] >> 4;
                    return port > 0 && port < 15 ? port : -1;
                }
            }
            return -1;
        }
    }
}
