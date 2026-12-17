using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace EssentialS3Osd
{
    class TrayApp : ApplicationContext
    {
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);

        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem switchItem, panelItem, showAItem, showBItem, thisPcItem, startupItem, languageItem, settingsItem, uninstallItem, exitItem;
        readonly Hotkey hotkey;
        readonly DdcWorker worker;
        readonly EventWaitHandle showPanelEvent;
        readonly Timer returnTimer;
        ControlPanel panel;
        Settings settings;
        IntPtr iconHandle = IntPtr.Zero;
        DateTime lastSwitch = DateTime.MinValue;
        DateTime lastHoverRefresh = DateTime.MinValue;

        public TrayApp(Settings loaded, bool showPanel)
        {
            settings = loaded;
            worker = new DdcWorker();

            menu = new ContextMenuStrip();
            switchItem = new ToolStripMenuItem("", null, delegate { Toggle(); });
            switchItem.Font = new Font(switchItem.Font, FontStyle.Bold);
            panelItem = new ToolStripMenuItem("", null, delegate { ShowPanel(); });
            showAItem = new ToolStripMenuItem("", null, delegate { SwitchTo(settings.InputA); });
            showBItem = new ToolStripMenuItem("", null, delegate { SwitchTo(settings.InputB); });
            thisPcItem = new ToolStripMenuItem("") { Enabled = false };
            startupItem = new ToolStripMenuItem("", null, delegate { Startup.Toggle(settings); });
            languageItem = new ToolStripMenuItem();
            for (int i = 0; i < Lang.Names.Length; i++)
            {
                string code = Lang.Codes[i];
                languageItem.DropDownItems.Add(new ToolStripMenuItem(Lang.Names[i], null, delegate { ChooseLanguage(code); }) { Tag = code });
            }
            settingsItem = new ToolStripMenuItem("", null, delegate { OpenSettings(); });
            uninstallItem = new ToolStripMenuItem("", null, delegate { Uninstall(); }) { Available = Uninstaller() != null };
            exitItem = new ToolStripMenuItem("", null, delegate { ExitThread(); });
            menu.Items.AddRange(new ToolStripItem[]
            {
                switchItem, panelItem, new ToolStripSeparator(),
                showAItem, showBItem, new ToolStripSeparator(),
                thisPcItem, startupItem, languageItem, settingsItem, uninstallItem, exitItem
            });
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

            ApplyLanguage();
            RefreshAll();

            // Opening the app again while it's running shows the panel.
            var ui = SynchronizationContext.Current;
            showPanelEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowPanelEvent);
            ThreadPool.RegisterWaitForSingleObject(showPanelEvent, delegate { ui.Post(delegate { ShowPanelInCorner(); }, null); }, null, -1, false);

            // The monitor doesn't answer while another profile is on screen: read it again when coming back to this one.
            returnTimer = new Timer { Interval = 1500 };
            returnTimer.Tick += delegate { returnTimer.Stop(); RefreshAll(); };
            SystemEvents.SessionSwitch += OnSessionSwitch;

            // --panel opens the monitor controls right away (handy for a desktop shortcut).
            if (showPanel)
            {
                var timer = new Timer { Interval = 300 };
                timer.Tick += delegate { timer.Dispose(); ShowPanelInCorner(); };
                timer.Start();
            }

            if (settings.IsNew)
                tray.ShowBalloonTip(5000, Lang.T("Monitor Control Panel is running"),
                    Lang.T("Click this icon or press {0} to switch the monitor to the other PC.", settings.Hotkey),
                    ToolTipIcon.Info);
        }

        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.ConsoleConnect) returnTimer.Start();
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

        void ShowPanelInCorner()
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            panel.ShowNear(new Point(area.Right, area.Bottom));
        }

        /// <summary>Puts every text in the current language. The panel is made again because its texts never change.</summary>
        void ApplyLanguage()
        {
            if (panel != null) panel.Dispose();
            panel = new ControlPanel(worker, () => settings);
            panel.SwitchRequested += delegate { Toggle(); };

            panelItem.Text = Lang.T("Monitor controls...");
            startupItem.Text = Lang.T("Start with Windows");
            languageItem.Text = Lang.T("Language");
            settingsItem.Text = Lang.T("Settings...");
            uninstallItem.Text = Lang.T("Uninstall...");
            exitItem.Text = Lang.T("Exit");
            foreach (ToolStripMenuItem item in languageItem.DropDownItems) item.Checked = (string)item.Tag == Lang.Current;
        }

        void ChooseLanguage(string code)
        {
            settings.Language = code;
            settings.Save();
            Lang.Use(code);
            ApplyLanguage();
            RefreshAll();
        }

        void RegisterHotkey()
        {
            string error;
            if (!hotkey.Register(settings.Hotkey, out error))
                tray.ShowBalloonTip(5000, "Monitor Control Panel", error, ToolTipIcon.Warning);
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
                    Lang.T("The monitor isn't answering. Make sure DDC/CI is turned on in the monitor's menu."),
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
                    Lang.T("The monitor didn't accept the switch to {0}.", settings.LabelFor(code)),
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
                string before = Lang.Current;
                Lang.Use(settings.Language);
                if (Lang.Current != before) ApplyLanguage();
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
            string thisLabel = settings.ThisPcInput >= 0 ? settings.LabelFor(settings.ThisPcInput) : Lang.T("unknown");

            switchItem.Text = Lang.T("Switch screen") + "\t" + settings.Hotkey;
            showAItem.Text = Lang.T(settings.InputA == settings.ThisPcInput ? "Show {0} (this PC)" : "Show {0}", settings.LabelA);
            showBItem.Text = Lang.T(settings.InputB == settings.ThisPcInput ? "Show {0} (this PC)" : "Show {0}", settings.LabelB);
            showAItem.Checked = showing == settings.InputA;
            showBItem.Checked = showing == settings.InputB;
            thisPcItem.Text = Lang.T("This PC is on {0}", thisLabel);
            startupItem.Checked = Startup.IsEnabled(settings);

            string tip = "Monitor Control Panel: " +
                (onThisPc ? Lang.T("showing this PC ({0})", thisLabel)
                : showing >= 0 ? Lang.T("showing the other PC ({0})", settings.LabelFor(showing))
                : Lang.T("the monitor isn't answering"));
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

        void OpenSettings()
        {
            if (!System.IO.File.Exists(Settings.FilePath)) settings.Save();
            Process.Start("notepad.exe", "\"" + Settings.FilePath + "\"");
        }

        /// <summary>The uninstaller that Setup puts next to the app, or null if the app wasn't installed with it.</summary>
        static string Uninstaller()
        {
            var files = System.IO.Directory.GetFiles(Application.StartupPath, "unins*.exe");
            return files.Length > 0 ? files[files.Length - 1] : null;
        }

        /// <summary>The uninstaller asks for confirmation, and for admin permission if it needs it. Then it closes the app.</summary>
        void Uninstall()
        {
            try { Process.Start(Uninstaller()); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Monitor Control Panel", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            returnTimer.Dispose();
            hotkey.Dispose();
            showPanelEvent.Dispose();
            worker.Dispose();
            panel.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            base.ExitThreadCore();
        }
    }
}
