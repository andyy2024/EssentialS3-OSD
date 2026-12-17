using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace EssentialS3Osd
{
    /// <summary>Simple key=value settings stored in %APPDATA%\EssentialS3-OSD\settings.ini.</summary>
    class Settings
    {
        // Samsung monitors use non-standard codes: HDMI 1 = 5, HDMI 2 = 6.
        // Most other brands use the MCCS standard: HDMI 1 = 17 (0x11), HDMI 2 = 18 (0x12), DisplayPort 1 = 15 (0x0F).
        public int InputA = 5;
        public string LabelA = "HDMI 1";
        public int InputB = 6;
        public string LabelB = "HDMI 2";
        public string Hotkey = "Ctrl+Alt+S";

        /// <summary>What a left-click on the tray icon does: "panel" (monitor controls) or "switch".</summary>
        public string LeftClick = "panel";

        /// <summary>Panel look: "auto" (same as Windows), "light" or "dark", and the accent color.</summary>
        public string Theme = "auto", Color = "Blue";

        /// <summary>"en", "es", or "auto" for the one picked in the installer (or the one in Windows if there's none).</summary>
        public string Language = "auto";

        /// <summary>False = this profile doesn't want the app at sign-in. Only used when installed for all users.</summary>
        public bool StartWithWindows = true;

        /// <summary>The input this PC is plugged into. Detected automatically; -1 = not known yet.</summary>
        public int ThisPcInput = -1;

        static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public static readonly string Folder = Path.Combine(AppData, "EssentialS3-OSD");
        public static readonly string FilePath = Path.Combine(Folder, "settings.ini");

        public DateTime LoadedStamp;

        /// <summary>True when the settings file didn't exist yet (first run on this PC).</summary>
        public bool IsNew;

        public string LabelFor(int code)
        {
            if (code == InputA) return LabelA;
            if (code == InputB) return LabelB;
            return Lang.T("input {0}", code);
        }

        /// <summary>
        /// Input code for an HDMI port number: the input whose name ends in that number ("HDMI 1"), or -1.
        /// </summary>
        public int InputForHdmiPort(int port)
        {
            if (port <= 0) return -1;
            if (IsHdmi(LabelA, port)) return InputA;
            if (IsHdmi(LabelB, port)) return InputB;
            // Renamed inputs ("Work PC"): fall back on the known HDMI codes (Samsung, then the MCCS standard).
            foreach (int code in new[] { 4 + port, 16 + port })
                if (code == InputA || code == InputB) return code;
            return -1;
        }

        static bool IsHdmi(string label, int port)
        {
            return label.Replace(" ", "").Equals("HDMI" + port, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Carries over the settings from when the app was called Screen Swap. The old file is left in place.</summary>
        static void CopyOldSettings(string oldFile, string newFile)
        {
            if (File.Exists(newFile) || !File.Exists(oldFile)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(newFile));
                File.Copy(oldFile, newFile);
            }
            catch (IOException) { }                 // start with the defaults
            catch (UnauthorizedAccessException) { }
        }

        public static Settings Load()
        {
            CopyOldSettings(Path.Combine(AppData, "ScreenSwap", "settings.ini"), FilePath);
            var s = new Settings();
            if (!File.Exists(FilePath))
            {
                s.Save();
                s.IsNew = true;
                return s;
            }
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Trim();
                switch (key)
                {
                    case "inputa": s.InputA = ParseCode(val, s.InputA); break;
                    case "labela": s.LabelA = val; break;
                    case "inputb": s.InputB = ParseCode(val, s.InputB); break;
                    case "labelb": s.LabelB = val; break;
                    case "hotkey": s.Hotkey = val; break;
                    case "leftclick": s.LeftClick = val; break;
                    case "theme": s.Theme = val; break;
                    case "color": s.Color = val; break;
                    case "language": s.Language = val; break;
                    case "startwithwindows": s.StartWithWindows = !val.Equals("no", StringComparison.OrdinalIgnoreCase); break;
                    case "thispcinput": s.ThisPcInput = ParseCode(val, -1); break;
                }
            }
            s.LoadedStamp = File.GetLastWriteTimeUtc(FilePath);
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var sb = new StringBuilder();
            sb.AppendLine("# Monitor Control Panel settings. Edit, save, then open the tray menu again to apply.");
            sb.AppendLine("# Input codes are the monitor's DDC/CI 'Input Source' (VCP 0x60) values.");
            sb.AppendLine("# Samsung: HDMI 1 = 5, HDMI 2 = 6.  Most other brands: HDMI 1 = 17, HDMI 2 = 18, DisplayPort = 15.");
            sb.AppendLine("InputA=" + InputA);
            sb.AppendLine("LabelA=" + LabelA);
            sb.AppendLine("InputB=" + InputB);
            sb.AppendLine("LabelB=" + LabelB);
            sb.AppendLine("# Examples: Ctrl+Alt+S, Ctrl+Shift+F12, Win+Alt+1");
            sb.AppendLine("Hotkey=" + Hotkey);
            sb.AppendLine("# Left-click on the tray icon: panel (monitor controls) or switch (switch right away)");
            sb.AppendLine("LeftClick=" + LeftClick);
            sb.AppendLine("# Panel look. Theme: auto, light or dark. Color: Blue, Purple, Pink, Red, Orange or Green");
            sb.AppendLine("Theme=" + Theme);
            sb.AppendLine("Color=" + Color);
            sb.AppendLine("# en, es, or auto: the language picked in the installer, or the one in Windows");
            sb.AppendLine("Language=" + Language);
            sb.AppendLine("# yes or no. Only used when the app is installed for all users");
            sb.AppendLine("StartWithWindows=" + (StartWithWindows ? "yes" : "no"));
            sb.AppendLine("# Detected automatically: the input this PC is connected to.");
            sb.AppendLine("ThisPcInput=" + ThisPcInput);
            File.WriteAllText(FilePath, sb.ToString());
            LoadedStamp = File.GetLastWriteTimeUtc(FilePath);
        }

        /// <summary>What was just picked in the installer wins over what this profile had chosen before.</summary>
        public void UseInstallerChoices()
        {
            if (Language == "auto" && StartWithWindows) return;
            Language = "auto";
            StartWithWindows = true;
            Save();
        }

        public bool ChangedOnDisk()
        {
            return File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) != LoadedStamp;
        }

        static int ParseCode(string val, int fallback)
        {
            int n;
            if (val.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(val.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n))
                return n;
            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                return n;
            return fallback;
        }
    }
}
