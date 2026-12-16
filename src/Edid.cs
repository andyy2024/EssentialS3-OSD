using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace EssentialS3Osd
{
    /// <summary>
    /// Reads the monitor's identification data (EDID) from Windows, mainly to find out which HDMI port of the
    /// monitor this PC is plugged into. Each HDMI port hands out its own copy of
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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE settings);

        /// <summary>What Windows knows about the monitor this app controls.</summary>
        public class MonitorData
        {
            public int Port = -1;      // HDMI port, or -1 if unknown
            public string Name = "";   // model name stored in the monitor
            public string Mode = "";   // e.g. "1920 x 1080, 60 Hz": what this PC is sending
        }

        /// <summary>HDMI port number of the first connected monitor that reports one, or -1.</summary>
        public static int HdmiPort() { return Find().Port; }

        /// <summary>The first connected monitor with an HDMI port number (skips a laptop's own screen), else the first one.</summary>
        public static MonitorData Find()
        {
            MonitorData first = null;
            for (uint a = 0; ; a++)
            {
                var adapter = NewDevice();
                if (!EnumDisplayDevices(null, a, ref adapter, 0)) return first ?? new MonitorData();
                for (uint m = 0; ; m++)
                {
                    var monitor = NewDevice();
                    if (!EnumDisplayDevices(adapter.DeviceName, m, ref monitor, GetDeviceInterfaceName)) break;
                    if ((monitor.StateFlags & DisplayDeviceActive) == 0) continue;
                    var edid = ReadEdid(monitor.DeviceID);
                    var data = new MonitorData { Port = PortFromEdid(edid), Name = NameFromEdid(edid), Mode = CurrentMode(adapter.DeviceName) };
                    if (data.Port > 0) return data;
                    if (first == null) first = data;
                }
            }
        }

        static string CurrentMode(string adapter)
        {
            var mode = new DEVMODE();
            mode.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            const int currentSettings = -1;
            if (!EnumDisplaySettings(adapter, currentSettings, ref mode)) return "";
            string size = mode.dmPelsWidth + " x " + mode.dmPelsHeight;
            uint hz = mode.dmDisplayFrequency;
            // Windows cuts video rates such as 59.94 Hz down to 59; monitors (and people) call that 60.
            if (hz == 23 || hz == 29 || hz == 59 || hz == 119 || hz == 143 || hz == 239) hz++;
            return hz > 1 ? size + ", " + hz + " Hz" : size;
        }

        /// <summary>Reads the model name from the EDID's descriptor blocks, or "".</summary>
        public static string NameFromEdid(byte[] edid)
        {
            if (edid == null || edid.Length < 128) return "";
            for (int i = 54; i <= 108; i += 18)
            {
                if (edid[i] != 0 || edid[i + 1] != 0 || edid[i + 2] != 0 || edid[i + 3] != 0xFC) continue;
                return System.Text.Encoding.ASCII.GetString(edid, i + 5, 13).Split('\n')[0].Trim();
            }
            return "";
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
