using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    /// <summary>
    /// Pop-up panel shown from the tray: switch button plus the monitor's picture settings.
    /// Codes were mapped on a Samsung S3 (LS24F32xG); see README for the table.
    /// </summary>
    class ControlPanel : Form
    {
        const byte VcpInput = 0x60, VcpPictureMode = 0x2D, VcpBrightness = 0x10, VcpContrast = 0x12,
                   VcpSharpness = 0x87, VcpEyeSaver = 0x0A, VcpColorTone = 0x14,
                   VcpRed = 0x16, VcpGreen = 0x18, VcpBlue = 0x1A, VcpScreenRatio = 0xDB,
                   VcpPcAvMode = 0xE4, VcpSaveEnergy = 0xF7, // these two are read-only on the S3
                   VcpPanelType = 0xB6, VcpChip = 0xC8, VcpVersion = 0xDF;

        static readonly byte[] AllCodes = { VcpInput, VcpPictureMode, VcpBrightness, VcpContrast, VcpSharpness,
                                            VcpEyeSaver, VcpColorTone, VcpRed, VcpGreen, VcpBlue, VcpScreenRatio,
                                            VcpPcAvMode, VcpSaveEnergy };

        static readonly string[] PictureModes = { "Entertain", "Graphic", "Eco", "Game Standard", "RPG", "RTS", "FPS", "Sports", "Original", "Custom" };
        // With "PC/AV Mode" set to AV the monitor has another list, and the numbers follow it.
        static readonly string[] PictureModesAv = { "Dynamic", "Standard", "Eco", "Movie", "Game Standard", "RPG", "RTS", "FPS", "Sports", "Original", "Custom" };
        static readonly string[] ColorTones = { "Cool", "Standard", "Warm 1", "Warm 2" };
        static readonly string[] EyeSaverLevels = { "Off", "Low", "High" };
        static readonly string[] ScreenRatios = { "Auto", "Wide" };
        // Names from the DDC/CI (MCCS) standard; the index is the value.
        static readonly string[] PanelTypes = { "", "CRT (shadow mask)", "CRT (aperture grill)", "LCD (active matrix)", "LCoS", "Plasma", "OLED", "EL" };
        static readonly string[] Chips = { "", "Conexant", "Genesis", "Macronix", "IDT", "MStar", "Myson", "Philips", "PixelWorks", "Realtek", "Sage",
                                           "Silicon Image", "SmartASIC", "STMicroelectronics", "Topro", "Trumpion", "Welltrend", "Samsung", "Novatek" };
        static readonly string[] InfoNames = { "Model", "Resolution", "Panel", "Control chip", "DDC/CI version" };

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        /// <summary>One labelled control: name on the left, value/status on the right, the control below.</summary>
        class Row
        {
            public byte Code;
            public Label Name, Value;
            public Control Control;
            public bool LockedByEyeSaver;
            public int Offset;      // sliders: shown value = raw - Offset (R/G/B use 50 so the menu's -50..+50 matches)
            public bool Advanced;   // only visible when "Advanced" is expanded
        }

        readonly DdcWorker worker;
        readonly Func<Settings> getSettings;
        readonly float k; // DPI scale
        Theme theme;

        readonly Label title, status, hint, advancedToggle, infoToggle;
        readonly FlatButton switchButton;
        readonly ThemeDot themeDot;
        readonly ToolTip tips = new ToolTip();
        readonly List<Row> rows = new List<Row>();
        readonly Row pictureRow, eyeRow;
        readonly Dropdown pictureMode;
        readonly Label[] infoNames = new Label[InfoNames.Length], infoValues = new Label[InfoNames.Length];
        bool advancedOpen, infoOpen; // only one of the two sections is open at a time, so the panel fits on screen
        bool anchoredBottom = true;
        int readGeneration;

        public event EventHandler SwitchRequested;

        /// <summary>When the panel last hid itself; lets a click on the tray icon close it instead of reopening it.</summary>
        public DateTime HiddenAt = DateTime.MinValue;

        public ControlPanel(DdcWorker worker, Func<Settings> getSettings)
        {
            this.worker = worker;
            this.getSettings = getSettings;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            Text = "Monitor Control Panel";
            Font = new Font("Segoe UI", 9f);

            title = NewLabel("Monitor Control Panel", new Font("Segoe UI Semibold", 11f));
            status = NewLabel("", Font);
            switchButton = new FlatButton { Text = "Switch", Font = new Font("Segoe UI Semibold", 9.5f) };
            switchButton.Click += delegate
            {
                Hide();
                var h = SwitchRequested;
                if (h != null) h(this, EventArgs.Empty);
            };
            themeDot = new ThemeDot { Font = Font };
            themeDot.UserChanged += delegate
            {
                var s = getSettings();
                s.Theme = themeDot.Mode;
                s.Color = themeDot.ColorName;
                s.Save();
                ApplyTheme();
            };
            themeDot.Menu.Closed += OnListClosed;
            tips.SetToolTip(themeDot, "Theme and color");
            Controls.AddRange(new Control[] { title, status, switchButton, themeDot });

            pictureMode = new Dropdown { Items = PictureModes, Font = Font };
            pictureMode.UserChanged += delegate { WriteAndRefresh(VcpPictureMode, pictureMode.SelectedIndex); };
            pictureMode.Menu.Closed += OnListClosed;
            pictureRow = AddRow(VcpPictureMode, "Picture mode", pictureMode, true, 0, false);

            AddSlider(VcpBrightness, "Brightness", true, 0, false);
            AddSlider(VcpContrast, "Contrast", false, 0, false);
            AddSlider(VcpSharpness, "Sharpness", false, 0, false);

            var eye = new Segmented { Items = EyeSaverLevels, Font = Font };
            eye.UserChanged += delegate { WriteAndRefresh(VcpEyeSaver, eye.SelectedIndex); };
            eyeRow = AddRow(VcpEyeSaver, "Eye Saver", eye, false, 0, false);

            var tone = new Segmented { Items = ColorTones, Font = Font };
            tone.UserChanged += delegate { worker.Write(VcpColorTone, tone.SelectedIndex); };
            AddRow(VcpColorTone, "Color tone", tone, true, 0, false);

            advancedToggle = NewLabel("", Font);
            advancedToggle.Cursor = Cursors.Hand;
            advancedToggle.Click += delegate { ToggleSection(!advancedOpen, false); };
            Controls.Add(advancedToggle);

            AddSlider(VcpRed, "Red", true, 50, true);
            AddSlider(VcpGreen, "Green", true, 50, true);
            AddSlider(VcpBlue, "Blue", true, 50, true);

            var ratio = new Segmented { Items = ScreenRatios, Font = Font };
            ratio.UserChanged += delegate { worker.Write(VcpScreenRatio, ratio.SelectedIndex); };
            AddRow(VcpScreenRatio, "Screen ratio", ratio, false, 0, true);

            infoToggle = NewLabel("", Font);
            infoToggle.Cursor = Cursors.Hand;
            infoToggle.Click += delegate { ToggleSection(false, !infoOpen); };
            Controls.Add(infoToggle);
            for (int i = 0; i < InfoNames.Length; i++)
            {
                infoNames[i] = NewLabel(InfoNames[i], Font);
                infoValues[i] = NewLabel("", Font);
                infoValues[i].TextAlign = ContentAlignment.MiddleRight;
                Controls.AddRange(new Control[] { infoNames[i], infoValues[i] });
            }

            hint = NewLabel("", new Font("Segoe UI", 8.25f));
            Controls.Add(hint);

            DoLayout();
            foreach (var r in rows) r.Control.Enabled = false;
        }

        Label NewLabel(string text, Font font)
        {
            return new Label { Text = text, Font = font, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        }

        Row AddRow(byte code, string name, Control control, bool lockedByEyeSaver, int offset, bool advanced)
        {
            var row = new Row
            {
                Code = code, Name = NewLabel(name, Font), Value = NewLabel("", Font), Control = control,
                LockedByEyeSaver = lockedByEyeSaver, Offset = offset, Advanced = advanced
            };
            row.Value.TextAlign = ContentAlignment.MiddleRight;
            Controls.AddRange(new Control[] { row.Name, row.Value, control });
            rows.Add(row);
            return row;
        }

        void AddSlider(byte code, string name, bool lockedByEyeSaver, int offset, bool advanced)
        {
            var slider = new FlatSlider();
            var row = AddRow(code, name, slider, lockedByEyeSaver, offset, advanced);
            slider.UserChanged += delegate
            {
                row.Value.Text = (slider.Value - row.Offset).ToString();
                worker.Write(code, slider.Value);
            };
        }

        int P(float v) { return (int)Math.Round(v * k); }

        void DoLayout()
        {
            const int w = 320, pad = 16, inner = w - pad * 2;
            title.Bounds = new Rectangle(P(pad), P(12), P(inner - 32), P(24));
            themeDot.Bounds = new Rectangle(P(w - pad - 23), P(12), P(24), P(24));
            status.Bounds = new Rectangle(P(pad), P(36), P(inner), P(20));
            switchButton.Bounds = new Rectangle(P(pad), P(64), P(inner), P(36));
            int y = 112;

            foreach (var r in rows)
            {
                if (r.Advanced && r == rows.Find(x => x.Advanced))
                {
                    // The "Advanced" toggle sits right before the first advanced row.
                    advancedToggle.Bounds = new Rectangle(P(pad), P(y), P(inner), P(24));
                    advancedToggle.Text = (advancedOpen ? "▾  " : "▸  ") + "Advanced: white balance, screen ratio";
                    y += 30;
                }
                bool visible = !r.Advanced || advancedOpen;
                r.Name.Visible = r.Value.Visible = r.Control.Visible = visible;
                if (!visible) continue;

                r.Name.Bounds = new Rectangle(P(pad), P(y), P(inner / 2), P(20));
                r.Value.Bounds = new Rectangle(P(pad + inner / 2), P(y), P(inner / 2), P(20));
                y += 20;
                if (r.Control is FlatSlider)
                {
                    r.Control.Bounds = new Rectangle(P(pad - 6), P(y), P(inner + 12), P(28));
                    y += 34;
                }
                else
                {
                    r.Control.Bounds = new Rectangle(P(pad), P(y + 2), P(inner), P(32));
                    y += 42;
                }
            }

            infoToggle.Bounds = new Rectangle(P(pad), P(y), P(inner), P(24));
            infoToggle.Text = (infoOpen ? "\u25BE  " : "\u25B8  ") + "Monitor info";
            y += 28;
            for (int i = 0; i < InfoNames.Length; i++)
            {
                infoNames[i].Visible = infoValues[i].Visible = infoOpen;
                if (!infoOpen) continue;
                infoNames[i].Bounds = new Rectangle(P(pad), P(y), P(110), P(20));
                infoValues[i].Bounds = new Rectangle(P(pad + 110), P(y), P(inner - 110), P(20));
                y += 22;
            }

            hint.Bounds = new Rectangle(P(pad), P(y + 4), P(inner), P(20));
            ClientSize = new Size(P(w), P(y + 34));
        }

        void ToggleSection(bool advanced, bool info)
        {
            int oldBottom = Bottom;
            advancedOpen = advanced;
            infoOpen = info;
            SuspendLayout();
            DoLayout();
            ResumeLayout();
            if (anchoredBottom) Top = oldBottom - Height;
            var wa = Screen.FromControl(this).WorkingArea;
            if (Top < wa.Top + P(12)) Top = wa.Top + P(12);
            if (infoOpen) LoadInfo();
        }

        /// <summary>Fills in "Monitor info". Read only when that section is open, since it never affects the controls.</summary>
        void LoadInfo()
        {
            worker.Run(() =>
            {
                var data = Edid.Find();
                var v = Ddc.ReadMany(VcpPanelType, VcpChip, VcpVersion);
                int[] version;
                var values = new[]
                {
                    data.Name, data.Mode, NameOf(v, VcpPanelType, PanelTypes), NameOf(v, VcpChip, Chips),
                    v.TryGetValue(VcpVersion, out version) ? (version[0] >> 8) + "." + (version[0] & 0xFF) : ""
                };
                OnUi(() =>
                {
                    for (int i = 0; i < values.Length; i++) infoValues[i].Text = values[i].Length > 0 ? values[i] : "Not reported";
                });
            });
        }

        static string NameOf(Dictionary<byte, int[]> v, byte code, string[] names)
        {
            int[] r;
            if (!v.TryGetValue(code, out r)) return "";
            int n = r[0] & 0xFF;
            return n < names.Length ? names[n] : "Unknown (" + n + ")";
        }

        void ApplyTheme()
        {
            var s = getSettings();
            themeDot.Mode = s.Theme;
            themeDot.ColorName = s.Color;
            theme = Theme.Create(s.Theme, s.Color);
            BackColor = theme.Back;
            foreach (Control c in Controls)
            {
                c.BackColor = theme.Back;
                c.ForeColor = theme.Text;
                var tc = c as ThemedControl;
                if (tc != null) { tc.Theme = theme; tc.UiScale = k; tc.Invalidate(); }
            }
            status.ForeColor = hint.ForeColor = advancedToggle.ForeColor = infoToggle.ForeColor = theme.SubText;
            foreach (var l in infoValues) l.ForeColor = theme.SubText;
            foreach (var r in rows) r.Value.ForeColor = theme.SubText;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                cp.ExStyle |= 0x80;       // WS_EX_TOOLWINDOW: keep it out of Alt+Tab
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND (Windows 11; ignored on 10)
            try { DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch (Exception) { }
        }

        /// <summary>Shows the panel next to the tray, near <paramref name="anchor"/> (the cursor).</summary>
        public void ShowNear(Point anchor)
        {
            ApplyTheme();
            hint.Text = "Tip: " + getSettings().Hotkey + " switches from anywhere";
            var wa = Screen.FromPoint(anchor).WorkingArea;
            int m = P(12);
            anchoredBottom = anchor.Y > wa.Top + wa.Height / 2;
            int x = Math.Max(wa.Left + m, Math.Min(anchor.X - Width / 2, wa.Right - Width - m));
            int y = anchoredBottom ? wa.Bottom - Height - m : wa.Top + m;
            Location = new Point(x, Math.Max(wa.Top + m, y));
            Show();
            Activate();
            SetForegroundWindow(Handle);
            RefreshFromMonitor(0);
            if (infoOpen) LoadInfo();
        }

        /// <summary>Reads every setting (after <paramref name="delayMs"/>) and updates the controls.</summary>
        public void RefreshFromMonitor(int delayMs)
        {
            int gen = ++readGeneration;
            if (delayMs == 0) status.Text = "Reading the monitor...";
            worker.Run(() =>
            {
                if (delayMs > 0) Thread.Sleep(delayMs);
                if (gen != readGeneration) return;
                var values = Ddc.ReadMany(AllCodes);
                // The monitor goes quiet for 1-3 s while it changes inputs: try again before giving up.
                for (int i = 0; i < 3 && !(values.ContainsKey(VcpInput) && values.ContainsKey(VcpBrightness)); i++)
                {
                    Thread.Sleep(1000);
                    if (gen != readGeneration) return;
                    values = Ddc.ReadMany(AllCodes);
                }
                OnUi(() => { if (gen == readGeneration) Apply(values); });
            });
        }

        /// <summary>For settings that change other settings (Picture Mode, Eye Saver): write, then re-read everything.</summary>
        void WriteAndRefresh(byte code, int value)
        {
            worker.Write(code, value);
            RefreshFromMonitor(800);
        }

        void OnUi(MethodInvoker action)
        {
            try
            {
                if (IsHandleCreated && !IsDisposed) BeginInvoke(action);
            }
            catch (InvalidOperationException) { } // closing
        }

        void Apply(Dictionary<byte, int[]> v)
        {
            var s = getSettings();
            if (!v.ContainsKey(VcpInput))
            {
                status.Text = "The monitor isn't answering";
                switchButton.Text = "Bring the screen here";
                switchButton.Enabled = s.ThisPcInput >= 0;
                foreach (var r in rows) { r.Control.Enabled = false; r.Value.Text = ""; }
                return;
            }

            int input = v[VcpInput][0] & 0xFF;
            // The monitor may answer while the other PC is on screen; the controls then change that PC's picture.
            status.Text = (input == s.ThisPcInput ? "Showing this PC" : "Showing the other PC") + "  \u00b7  " + s.LabelFor(input);
            int target = input == s.InputA ? s.InputB : s.InputA;
            switchButton.Text = target == s.ThisPcInput ? "Bring the screen here" : "Switch to " + s.LabelFor(target);
            switchButton.Enabled = true;

            int[] eye;
            bool eyeSaverOn = v.TryGetValue(VcpEyeSaver, out eye) && eye[0] > 0 && eye[0] <= eye[1];
            int[] saveEnergy, av;
            bool saveEnergyOn = v.TryGetValue(VcpSaveEnergy, out saveEnergy) && saveEnergy[0] > 0;
            pictureMode.Items = v.TryGetValue(VcpPcAvMode, out av) && av[0] == 1 ? PictureModesAv : PictureModes;
            foreach (var r in rows) ApplyRow(r, v, eyeSaverOn, saveEnergyOn);
        }

        void ApplyRow(Row r, Dictionary<byte, int[]> v, bool eyeSaverOn, bool saveEnergyOn)
        {
            int[] val;
            if (!v.TryGetValue(r.Code, out val) || val[1] <= 0)
            {
                r.Control.Enabled = false;
                r.Value.Text = "Not available";
                return;
            }
            int cur = val[0], max = val[1];
            // Samsung reports an out-of-range value (253) while a setting is greyed out. White balance is greyed
            // by Eye Saver without reporting 253, so Eye Saver locks are also applied from what we know.
            bool locked = cur > max || (eyeSaverOn && r.LockedByEyeSaver);

            var slider = r.Control as FlatSlider;
            var seg = r.Control as Segmented;
            var drop = r.Control as Dropdown;
            if (slider != null)
            {
                slider.Maximum = max;
                if (cur <= max) slider.Value = cur;
                r.Value.Text = cur <= max ? (cur - r.Offset).ToString() : "";
            }
            else if (seg != null)
            {
                seg.SelectedIndex = cur < seg.Items.Length ? cur : -1;
                r.Value.Text = "";
            }
            else if (drop != null)
            {
                drop.SelectedIndex = cur < drop.Items.Length ? cur : -1;
                drop.Placeholder = cur > max ? "" : "Mode " + cur;
                r.Value.Text = "";
            }

            if (locked)
                r.Value.Text = eyeSaverOn && r.LockedByEyeSaver ? "Locked by Eye Saver"
                             : saveEnergyOn && r.Code == VcpBrightness ? "Locked by Save Energy"
                             : "Locked";
            r.Control.Enabled = !locked;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (pictureMode.IsOpen || themeDot.IsOpen) return; // focus moved to one of our own lists
            Hide();
        }

        /// <summary>
        /// One of our lists closed. If that was because the user clicked another window, close the panel too:
        /// OnDeactivate skipped it while the list was open.
        /// </summary>
        void OnListClosed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            bool chosen = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked || e.CloseReason == ToolStripDropDownCloseReason.Keyboard;
            OnUi(() =>
            {
                if (!Visible || pictureMode.IsOpen || themeDot.IsOpen || GetForegroundWindow() == Handle) return;
                if (chosen) Activate(); else Hide();
            });
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) HiddenAt = DateTime.Now;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Keep the window around for next time unless the app is exiting.
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            base.OnFormClosing(e);
        }
    }
}
