using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace EssentialS3Osd
{
    /// <summary>
    /// Talks to the monitor over DDC/CI (the control channel inside the HDMI/DP cable)
    /// using the Monitor Configuration API in dxva2.dll. VCP code 0x60 is "Input Source".
    /// </summary>
    static class Ddc
    {
        const byte VcpInputSource = 0x60;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte code, IntPtr type, out uint current, out uint maximum);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool SetVCPFeature(IntPtr hMonitor, byte code, uint value);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);

        // DDC/CI is one slow serial bus per monitor: never let two threads talk to it at once.
        static readonly object BusLock = new object();

        /// <summary>Opens every physical monitor, hands the handles to <paramref name="work"/>, then closes them.</summary>
        static void WithMonitors(Action<List<IntPtr>> work)
        {
            lock (BusLock) WithMonitorsUnlocked(work);
        }

        static void WithMonitorsUnlocked(Action<List<IntPtr>> work)
        {
            var hmons = new List<IntPtr>();
            MonitorEnumProc callback = (h, dc, r, d) => { hmons.Add(h); return true; };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);

            var opened = new List<PHYSICAL_MONITOR[]>();
            var handles = new List<IntPtr>();
            try
            {
                foreach (var hmon in hmons)
                {
                    uint count;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hmon, out count) || count == 0) continue;
                    var arr = new PHYSICAL_MONITOR[count];
                    if (!GetPhysicalMonitorsFromHMONITOR(hmon, count, arr)) continue;
                    opened.Add(arr);
                    foreach (var pm in arr) handles.Add(pm.hPhysicalMonitor);
                }
                work(handles);
            }
            finally
            {
                foreach (var arr in opened) DestroyPhysicalMonitors((uint)arr.Length, arr);
            }
        }

        static int TryRead(IntPtr handle)
        {
            int cur, max;
            return TryRead(handle, VcpInputSource, out cur, out max) ? (cur & 0xFF) : -1;
        }

        static bool TryRead(IntPtr handle, byte code, out int current, out int maximum)
        {
            // DDC/CI is a slow, sometimes flaky bus: retry a couple of times.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint cur, max;
                if (GetVCPFeatureAndVCPFeatureReply(handle, code, IntPtr.Zero, out cur, out max))
                {
                    current = (int)cur;
                    maximum = (int)max;
                    return true;
                }
                Thread.Sleep(40);
            }
            current = maximum = -1;
            return false;
        }

        /// <summary>
        /// Reads several VCP codes from the first monitor that answers.
        /// Returns code -> {current, max}; codes that didn't answer are missing. Empty if no monitor answers.
        /// </summary>
        public static Dictionary<byte, int[]> ReadMany(params byte[] codes)
        {
            var result = new Dictionary<byte, int[]>();
            WithMonitors(handles =>
            {
                foreach (var h in handles)
                {
                    if (TryRead(h) < 0) continue; // not answering (e.g. a laptop's own screen)
                    foreach (var code in codes)
                    {
                        int cur, max;
                        if (TryRead(h, code, out cur, out max)) result[code] = new[] { cur, max };
                    }
                    return;
                }
            });
            return result;
        }

        /// <summary>Writes a VCP code on the first monitor that answers. False if none answers or it refuses.</summary>
        public static bool Write(byte code, int value)
        {
            bool ok = false;
            WithMonitors(handles =>
            {
                foreach (var h in handles)
                {
                    if (TryRead(h) < 0) continue;
                    ok = SetVCPFeature(h, code, (uint)value);
                    return;
                }
            });
            return ok;
        }

        /// <summary>
        /// Returns the code of the input on screen, or -1 if no monitor answers (e.g. while it is switching).
        /// An answer does NOT mean this PC is on screen: some monitors also answer the PC on the hidden input.
        /// </summary>
        public static int ReadInput()
        {
            int result = -1;
            WithMonitors(handles =>
            {
                foreach (var h in handles)
                {
                    result = TryRead(h);
                    if (result >= 0) return;
                }
            });
            return result;
        }

        /// <summary>
        /// Sends the input-switch command. Goes to the first monitor that answers DDC/CI;
        /// if none answers it is sent to all of them, since some monitors only refuse reads
        /// from the input that isn't on screen.
        /// </summary>
        public static bool SetInput(int code)
        {
            bool sent = false;
            WithMonitors(handles =>
            {
                foreach (var h in handles)
                {
                    if (TryRead(h) >= 0)
                    {
                        sent = SetVCPFeature(h, VcpInputSource, (uint)code);
                        return;
                    }
                }
                foreach (var h in handles)
                    sent |= SetVCPFeature(h, VcpInputSource, (uint)code);
            });
            return sent;
        }
    }
}
