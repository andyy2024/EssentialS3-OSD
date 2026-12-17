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

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string className, string title);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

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
        // Position (see SetArea): the panel grows away from "edge", which is next to the cursor.
        Rectangle screenArea;
        int edge, mainLeft;
        bool anchoredBottom = true, sideColumn, columnOnLeft;
        int readGeneration;
        readonly System.Windows.Forms.Timer unfocusedTimer = new System.Windows.Forms.Timer { Interval = 50 };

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
            switchButton = new FlatButton { Text = Lang.T("Switch"), Font = new Font("Segoe UI Semibold", 9.5f) };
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
            tips.SetToolTip(themeDot, Lang.T("Theme and color"));
            Controls.AddRange(new Control[] { title, status, switchButton, themeDot });

            pictureMode = new Dropdown { Items = Lang.All(PictureModes), Font = Font };
            pictureMode.UserChanged += delegate { WriteAndRefresh(VcpPictureMode, pictureMode.SelectedIndex); };
            pictureMode.Menu.Closed += OnListClosed;
            pictureRow = AddRow(VcpPictureMode, "Picture mode", pictureMode, true, 0, false);

            AddSlider(VcpBrightness, "Brightness", true, 0, false);
            AddSlider(VcpContrast, "Contrast", false, 0, false);
            AddSlider(VcpSharpness, "Sharpness", false, 0, false);

            var eye = new Segmented { Items = Lang.All(EyeSaverLevels), Font = Font };
            eye.UserChanged += delegate { WriteAndRefresh(VcpEyeSaver, eye.SelectedIndex); };
            eyeRow = AddRow(VcpEyeSaver, "Eye Saver", eye, false, 0, false);

            var tone = new Segmented { Items = Lang.All(ColorTones), Font = Font };
            tone.UserChanged += delegate { worker.Write(VcpColorTone, tone.SelectedIndex); };
            AddRow(VcpColorTone, "Color tone", tone, true, 0, false);

            advancedToggle = NewLabel("", Font);
            advancedToggle.Cursor = Cursors.Hand;
            advancedToggle.Click += delegate { ToggleSection(!advancedOpen, false); };
            Controls.Add(advancedToggle);

            AddSlider(VcpRed, "Red", true, 50, true);
            AddSlider(VcpGreen, "Green", true, 50, true);
            AddSlider(VcpBlue, "Blue", true, 50, true);

            var ratio = new Segmented { Items = Lang.All(ScreenRatios), Font = Font };
            ratio.UserChanged += delegate { worker.Write(VcpScreenRatio, ratio.SelectedIndex); };
            AddRow(VcpScreenRatio, "Screen ratio", ratio, false, 0, true);

            infoToggle = NewLabel("", Font);
            infoToggle.Cursor = Cursors.Hand;
            infoToggle.Click += delegate { ToggleSection(false, !infoOpen); };
            Controls.Add(infoToggle);
            for (int i = 0; i < InfoNames.Length; i++)
            {
                infoNames[i] = NewLabel(Lang.T(InfoNames[i]), Font);
                infoValues[i] = NewLabel("", Font);
                infoValues[i].TextAlign = ContentAlignment.MiddleRight;
                Controls.AddRange(new Control[] { infoNames[i], infoValues[i] });
            }

            hint = NewLabel("", new Font("Segoe UI", 8.25f));
            Controls.Add(hint);

            unfocusedTimer.Tick += delegate { CloseIfClickedElsewhere(); };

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
                Code = code, Name = NewLabel(Lang.T(name), Font), Value = NewLabel("", Font), Control = control,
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

        const int ColumnWidth = 320, Pad = 16, Inner = ColumnWidth - Pad * 2; // before DPI scaling

        /// <summary>
        /// Places every control. The open section goes below its title or, with <see cref="sideColumn"/>, in a second
        /// column next to the main one.
        /// </summary>
        void DoLayout()
        {
            int main = sideColumn && columnOnLeft ? ColumnWidth : 0;         // x of the main column
            int side = sideColumn ? (columnOnLeft ? 0 : ColumnWidth) : main; // x of the open section
            int sideBottom = 0;
            title.Bounds = new Rectangle(P(main + Pad), P(12), P(Inner - 32), P(24));
            themeDot.Bounds = new Rectangle(P(main + ColumnWidth - Pad - 23), P(12), P(24), P(24));
            status.Bounds = new Rectangle(P(main + Pad), P(36), P(Inner), P(20));
            switchButton.Bounds = new Rectangle(P(main + Pad), P(64), P(Inner), P(36));

            int y = 112;
            foreach (var r in rows) if (!r.Advanced) y = PlaceRow(r, main, y);

            advancedToggle.Bounds = new Rectangle(P(main + Pad), P(y), P(Inner), P(24));
            advancedToggle.Text = (advancedOpen ? "\u25BE  " : "\u25B8  ") + Lang.T("Advanced: white balance, screen ratio");
            y += 30;
            int sy = sideColumn ? Pad : y;
            foreach (var r in rows)
            {
                if (!r.Advanced) continue;
                r.Name.Visible = r.Value.Visible = r.Control.Visible = advancedOpen;
                if (advancedOpen) sy = PlaceRow(r, side, sy);
            }
            if (sideColumn) sideBottom = sy; else y = sy;

            infoToggle.Bounds = new Rectangle(P(main + Pad), P(y), P(Inner), P(24));
            infoToggle.Text = (infoOpen ? "\u25BE  " : "\u25B8  ") + Lang.T("Monitor info");
            y += 28;
            sy = sideColumn ? Pad : y;
            for (int i = 0; i < InfoNames.Length; i++)
            {
                infoNames[i].Visible = infoValues[i].Visible = infoOpen;
                if (!infoOpen) continue;
                infoNames[i].Bounds = new Rectangle(P(side + Pad), P(sy), P(110), P(20));
                infoValues[i].Bounds = new Rectangle(P(side + Pad + 110), P(sy), P(Inner - 110), P(20));
                sy += 22;
            }
            if (sideColumn) sideBottom = Math.Max(sideBottom, sy); else y = sy;

            hint.Bounds = new Rectangle(P(main + Pad), P(y + 4), P(Inner), P(20));
            ClientSize = new Size(P(sideColumn ? ColumnWidth * 2 : ColumnWidth), P(Math.Max(y + 34, sideBottom + 8)));
            Invalidate();
        }

        /// <summary>Places one row at (<paramref name="x"/>, <paramref name="y"/>) and returns where the next one goes.</summary>
        int PlaceRow(Row r, int x, int y)
        {
            r.Name.Bounds = new Rectangle(P(x + Pad), P(y), P(Inner / 2), P(20));
            r.Value.Bounds = new Rectangle(P(x + Pad + Inner / 2), P(y), P(Inner / 2), P(20));
            if (r.Control is FlatSlider)
            {
                r.Control.Bounds = new Rectangle(P(x + Pad - 6), P(y + 20), P(Inner + 12), P(28));
                return y + 54;
            }
            r.Control.Bounds = new Rectangle(P(x + Pad), P(y + 22), P(Inner), P(32));
            return y + 62;
        }

        /// <summary>Line between the two columns.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!sideColumn || theme == null) return;
            using (var pen = new Pen(theme.Border)) e.Graphics.DrawLine(pen, P(ColumnWidth), P(Pad), P(ColumnWidth), Height - P(Pad));
        }

        void ToggleSection(bool advanced, bool info)
        {
            advancedOpen = advanced;
            infoOpen = info;
            Arrange();
            if (infoOpen) LoadInfo();
        }

        /// <summary>
        /// Remembers where the panel can go: between the edge of the screen and the cursor, without covering the taskbar.
        /// </summary>
        /// <param name="anchor">Where the user clicked.</param>
        /// <param name="area">Usable part of the screen. It includes the taskbar when that hides automatically.</param>
        /// <param name="taskbar">The taskbar if that's what was clicked, else empty.</param>
        void SetArea(Point anchor, Rectangle area, Rectangle taskbar)
        {
            int m = P(12), gap = P(20); // the gap leaves the clicked icon visible
            screenArea = Rectangle.Inflate(area, -m, -m);
            anchoredBottom = anchor.Y > area.Top + area.Height / 2;
            bool horizontal = taskbar.Width > taskbar.Height;
            if (anchoredBottom)
            {
                edge = Math.Min(screenArea.Bottom, anchor.Y - gap);
                if (horizontal) edge = Math.Min(edge, taskbar.Top - m);
            }
            else
            {
                edge = Math.Max(screenArea.Top, anchor.Y + gap);
                if (horizontal) edge = Math.Max(edge, taskbar.Bottom + m);
            }
            int width = P(ColumnWidth);
            mainLeft = Math.Max(screenArea.Left, Math.Min(anchor.X - width / 2, screenArea.Right - width));
            columnOnLeft = mainLeft - width >= screenArea.Left;
        }

        /// <summary>Lays out and positions the panel. A section that doesn't fit in the height goes to the side.</summary>
        void Arrange()
        {
            SuspendLayout();
            sideColumn = false;
            DoLayout();
            int available = anchoredBottom ? edge - screenArea.Top : screenArea.Bottom - edge;
            if ((advancedOpen || infoOpen) && Height > available && screenArea.Width >= P(ColumnWidth * 2))
            {
                sideColumn = true;
                DoLayout();
            }
            ResumeLayout();
            int x = sideColumn && columnOnLeft ? mainLeft - P(ColumnWidth) : mainLeft;
            int y = anchoredBottom ? edge - Height : edge;
            // Still too tall: use the whole screen, even if that covers the cursor.
            x = Math.Max(screenArea.Left, Math.Min(x, screenArea.Right - Width));
            y = Math.Max(screenArea.Top, Math.Min(y, screenArea.Bottom - Height));
            Location = new Point(x, y);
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
                    for (int i = 0; i < values.Length; i++) infoValues[i].Text = values[i].Length > 0 ? values[i] : Lang.T("Not reported");
                });
            });
        }

        static string NameOf(Dictionary<byte, int[]> v, byte code, string[] names)
        {
            int[] r;
            if (!v.TryGetValue(code, out r)) return "";
            int n = r[0] & 0xFF;
            return n < names.Length ? Lang.T(names[n]) : Lang.T("Unknown ({0})", n);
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

        /// <summary>The taskbar, if it's at that point of the screen right now.</summary>
        static Rectangle TaskbarAt(Point p)
        {
            RECT r;
            if (!GetWindowRect(FindWindow("Shell_TrayWnd", null), out r)) return Rectangle.Empty;
            var bar = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            return bar.Contains(p) ? bar : Rectangle.Empty;
        }

        /// <summary>Shows the panel next to the tray, near <paramref name="anchor"/> (the cursor).</summary>
        public void ShowNear(Point anchor)
        {
            ApplyTheme();
            hint.Text = Lang.T("Tip: {0} switches from anywhere", getSettings().Hotkey);
            SetArea(anchor, Screen.FromPoint(anchor).WorkingArea, TaskbarAt(anchor));
            Arrange();
            Show();
            Activate();
            SetForegroundWindow(Handle);
            ClickedSinceLastCall(); // forget the click that opened the panel
            unfocusedTimer.Start();
            RefreshFromMonitor(0);
            if (infoOpen) LoadInfo();
        }

        /// <summary>Reads every setting (after <paramref name="delayMs"/>) and updates the controls.</summary>
        public void RefreshFromMonitor(int delayMs)
        {
            int gen = ++readGeneration;
            if (delayMs == 0) status.Text = Lang.T("Reading the monitor...");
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
                status.Text = Lang.T("The monitor isn't answering");
                switchButton.Text = Lang.T("Bring the screen here");
                switchButton.Enabled = s.ThisPcInput >= 0;
                foreach (var r in rows) { r.Control.Enabled = false; r.Value.Text = ""; }
                return;
            }

            int input = v[VcpInput][0] & 0xFF;
            // The monitor may answer while the other PC is on screen; the controls then change that PC's picture.
            status.Text = Lang.T(input == s.ThisPcInput ? "Showing this PC" : "Showing the other PC") + "  \u00b7  " + s.LabelFor(input);
            int target = input == s.InputA ? s.InputB : s.InputA;
            switchButton.Text = target == s.ThisPcInput ? Lang.T("Bring the screen here") : Lang.T("Switch to {0}", s.LabelFor(target));
            switchButton.Enabled = true;

            int[] eye;
            bool eyeSaverOn = v.TryGetValue(VcpEyeSaver, out eye) && eye[0] > 0 && eye[0] <= eye[1];
            int[] saveEnergy, av;
            bool saveEnergyOn = v.TryGetValue(VcpSaveEnergy, out saveEnergy) && saveEnergy[0] > 0;
            pictureMode.Items = v.TryGetValue(VcpPcAvMode, out av) && av[0] == 1 ? Lang.All(PictureModesAv) : Lang.All(PictureModes);
            foreach (var r in rows) ApplyRow(r, v, eyeSaverOn, saveEnergyOn);
        }

        void ApplyRow(Row r, Dictionary<byte, int[]> v, bool eyeSaverOn, bool saveEnergyOn)
        {
            int[] val;
            if (!v.TryGetValue(r.Code, out val) || val[1] <= 0)
            {
                r.Control.Enabled = false;
                r.Value.Text = Lang.T("Not available");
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
                drop.Placeholder = cur > max ? "" : Lang.T("Mode {0}", cur);
                r.Value.Text = "";
            }

            if (locked)
                r.Value.Text = Lang.T(eyeSaverOn && r.LockedByEyeSaver ? "Locked by Eye Saver"
                             : saveEnergyOn && r.Code == VcpBrightness ? "Locked by Save Energy"
                             : "Locked");
            r.Control.Enabled = !locked;
        }

        /// <summary>
        /// Windows may refuse to give the panel the focus when something else opens it, like the installer. It can't lose
        /// what it doesn't have, so OnDeactivate won't close it: until it gets the focus, watch for clicks elsewhere.
        /// </summary>
        void CloseIfClickedElsewhere()
        {
            if (!Visible || GetForegroundWindow() == Handle) { unfocusedTimer.Stop(); return; }
            if (pictureMode.IsOpen || themeDot.IsOpen) return;
            if (ClickedSinceLastCall() && !Bounds.Contains(Cursor.Position)) Hide();
        }

        static bool ClickedSinceLastCall()
        {
            bool clicked = false;
            foreach (int button in new[] { 1, 2, 4 }) // left, right and middle
                if (GetAsyncKeyState(button) != 0) clicked = true;
            return clicked;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) unfocusedTimer.Dispose();
            base.Dispose(disposing);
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
