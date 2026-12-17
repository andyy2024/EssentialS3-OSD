using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EssentialS3Osd
{
    class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "EssentialS3-OSD", OldRunValue = "ScreenSwap"; // the app used to be called Screen Swap

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);

        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem switchItem, showAItem, showBItem, thisPcItem, startupItem;
        readonly Hotkey hotkey;
        readonly DdcWorker worker;
        readonly ControlPanel panel;
        Settings settings;
        IntPtr iconHandle = IntPtr.Zero;
        DateTime lastSwitch = DateTime.MinValue;
        DateTime lastHoverRefresh = DateTime.MinValue;

        public TrayApp(bool showPanel)
        {
            settings = Settings.Load();
            MoveOldStartup();
            worker = new DdcWorker();
            panel = new ControlPanel(worker, () => settings);
            panel.SwitchRequested += delegate { Toggle(); };

            menu = new ContextMenuStrip();
            switchItem = new ToolStripMenuItem("Switch screen", null, delegate { Toggle(); });
            switchItem.Font = new Font(switchItem.Font, FontStyle.Bold);
            showAItem = new ToolStripMenuItem("", null, delegate { SwitchTo(settings.InputA); });
            showBItem = new ToolStripMenuItem("", null, delegate { SwitchTo(settings.InputB); });
            thisPcItem = new ToolStripMenuItem("") { Enabled = false };
            startupItem = new ToolStripMenuItem("Start with Windows", null, delegate { ToggleStartup(); });
            menu.Items.Add(switchItem);
            menu.Items.Add(new ToolStripMenuItem("Monitor controls...", null, delegate { ShowPanel(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(showAItem);
            menu.Items.Add(showBItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(thisPcItem);
            menu.Items.Add(startupItem);
            menu.Items.Add(new ToolStripMenuItem("Settings...", null, delegate { OpenSettings(); }));
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));
            menu.Opening += delegate { RefreshAll(); };

            tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (string.Equals(settings.LeftClick, "switch", StringComparison.OrdinalIgnoreCase)) Toggle();
                else TogglePanel();
            };
            tray.MouseMove += delegate { RefreshOnHover(); };

            hotkey = new Hotkey();
            hotkey.Pressed += delegate { Toggle(); };
            RegisterHotkey();

            RefreshAll();

            // --panel opens the monitor controls right away (handy for a desktop shortcut).
            if (showPanel)
            {
                var timer = new Timer { Interval = 300 };
                timer.Tick += delegate { timer.Dispose(); panel.ShowNear(new Point(Screen.PrimaryScreen.WorkingArea.Right, Screen.PrimaryScreen.WorkingArea.Bottom)); };
                timer.Start();
            }

            if (settings.IsNew)
                tray.ShowBalloonTip(5000, "Monitor Control Panel is running",
                    "Click this icon or press " + settings.Hotkey + " to switch the monitor to the other PC.",
                    ToolTipIcon.Info);
        }

        void TogglePanel()
        {
            if (panel.Visible) { panel.Hide(); return; }
            // Clicking the icon while the panel is open first hides it (it loses focus): don't reopen it.
            if ((DateTime.Now - panel.HiddenAt).TotalMilliseconds < 400) return;
            ShowPanel();
        }

        void ShowPanel()
        {
            panel.ShowNear(Cursor.Position);
        }

        void RegisterHotkey()
        {
            string error;
            if (!hotkey.Register(settings.Hotkey, out error))
                tray.ShowBalloonTip(5000, "Monitor Control Panel", error + " Change it under Settings.", ToolTipIcon.Warning);
        }

        /// <summary>Switch the monitor to whichever input is not the one it's showing now.</summary>
        void Toggle()
        {
            if ((DateTime.Now - lastSwitch).TotalMilliseconds < 1500) return; // monitor is still switching

            int current = ReadInput();
            int target;
            if (current >= 0)
                target = current == settings.InputA ? settings.InputB : settings.InputA;
            else if (settings.ThisPcInput >= 0)
                target = settings.ThisPcInput; // probably showing the other PC: try to pull it back here
            else
            {
                tray.ShowBalloonTip(4000, "Monitor Control Panel",
                    "The monitor isn't answering. Make sure DDC/CI is turned on in the monitor's menu.",
                    ToolTipIcon.Warning);
                return;
            }
            SwitchTo(target);
        }

        void SwitchTo(int code)
        {
            lastSwitch = DateTime.Now;
            if (!Ddc.SetInput(code))
            {
                tray.ShowBalloonTip(4000, "Monitor Control Panel",
                    "The monitor didn't accept the switch to " + settings.LabelFor(code) + ".",
                    ToolTipIcon.Warning);
                return;
            }
            ShowState(code);
        }

        /// <summary>Reads which input is on screen, and makes sure we know which one this PC is on.</summary>
        int ReadInput()
        {
            int current = Ddc.ReadInput();
            // The HDMI port is certain. Without it (DisplayPort, some adapters), assume that the PC was on screen
            // the first time the app ran, and never change that guess: the monitor may answer the hidden PC too.
            int mine = settings.InputForHdmiPort(Edid.HdmiPort());
            if (mine < 0) mine = settings.ThisPcInput >= 0 ? settings.ThisPcInput : current;
            if (mine >= 0 && mine != settings.ThisPcInput)
            {
                settings.ThisPcInput = mine;
                settings.Save();
            }
            return current;
        }

        void RefreshAll()
        {
            if (settings.ChangedOnDisk())
            {
                settings = Settings.Load();
                RegisterHotkey();
            }
            // Right after a switch the monitor is busy; trust what we sent.
            if ((DateTime.Now - lastSwitch).TotalMilliseconds < 3000) return;
            ShowState(ReadInput());
        }

        void RefreshOnHover()
        {
            if ((DateTime.Now - lastHoverRefresh).TotalSeconds < 3) return;
            lastHoverRefresh = DateTime.Now;
            RefreshAll();
        }

        /// <summary>Updates icon, tooltip and menu. <paramref name="showing"/> = input on screen, or -1 if unknown.</summary>
        void ShowState(int showing)
        {
            bool onThisPc = showing >= 0 && showing == settings.ThisPcInput;
            string thisLabel = settings.ThisPcInput >= 0 ? settings.LabelFor(settings.ThisPcInput) : "unknown";

            switchItem.Text = "Switch screen\t" + settings.Hotkey;
            showAItem.Text = "Show " + settings.LabelA + (settings.InputA == settings.ThisPcInput ? " (this PC)" : "");
            showBItem.Text = "Show " + settings.LabelB + (settings.InputB == settings.ThisPcInput ? " (this PC)" : "");
            showAItem.Checked = showing == settings.InputA;
            showBItem.Checked = showing == settings.InputB;
            thisPcItem.Text = "This PC is on " + thisLabel;
            startupItem.Checked = IsStartupEnabled();

            string tip = onThisPc ? "Monitor Control Panel: showing this PC (" + thisLabel + ")"
                       : showing >= 0 ? "Monitor Control Panel: showing the other PC (" + settings.LabelFor(showing) + ")"
                       : "Monitor Control Panel: the monitor isn't answering";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            SetIcon(ShortName(settings.ThisPcInput >= 0 ? thisLabel : "?"), onThisPc);
        }

        static string ShortName(string label)
        {
            label = label.Trim();
            if (label.Length == 0) return "?";
            char last = label[label.Length - 1];
            return char.IsDigit(last) ? last.ToString() : label.Substring(0, 1).ToUpperInvariant();
        }

        /// <summary>Draws a small rounded badge: blue when this PC is on screen, gray when the other one is.</summary>
        void SetIcon(string text, bool active)
        {
            int size = SystemInformation.SmallIconSize.Width;
            using (var bmp = new Bitmap(size, size))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var back = active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(107, 114, 128);
                float r = size / 4f;
                using (var path = new GraphicsPath())
                using (var brush = new SolidBrush(back))
                {
                    float w = size - 1;
                    path.AddArc(0, 0, r * 2, r * 2, 180, 90);
                    path.AddArc(w - r * 2, 0, r * 2, r * 2, 270, 90);
                    path.AddArc(w - r * 2, w - r * 2, r * 2, r * 2, 0, 90);
                    path.AddArc(0, w - r * 2, r * 2, r * 2, 90, 90);
                    path.CloseFigure();
                    g.FillPath(brush, path);
                }
                using (var font = new Font("Segoe UI", size * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, size, size + 1), fmt);
                }

                IntPtr newHandle = bmp.GetHicon();
                tray.Icon = Icon.FromHandle(newHandle);
                if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
                iconHandle = newHandle;
            }
        }

        /// <summary>"Start with Windows" set up under the old name would point to a file that no longer exists.</summary>
        static void MoveOldStartup()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key.GetValue(OldRunValue) == null) return;
                key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"");
                key.DeleteValue(OldRunValue, false);
            }
        }

        static bool IsStartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue(RunValue) != null;
        }

        void ToggleStartup()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key.GetValue(RunValue) != null) key.DeleteValue(RunValue, false);
                else key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"");
            }
            startupItem.Checked = IsStartupEnabled();
        }

        void OpenSettings()
        {
            if (!System.IO.File.Exists(Settings.FilePath)) settings.Save();
            Process.Start("notepad.exe", "\"" + Settings.FilePath + "\"");
        }

        protected override void ExitThreadCore()
        {
            hotkey.Dispose();
            worker.Dispose();
            panel.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            base.ExitThreadCore();
        }
    }
}
