using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ScreenSwap
{
    /// <summary>Pop-up panel shown from the tray: switch button, brightness, contrast, Eye Saver.</summary>
    class ControlPanel : Form
    {
        // DDC/CI VCP codes. 0x10/0x12 are MCCS standard; 0x0A is where Samsung exposes Eye Saver Mode.
        const byte VcpInput = 0x60, VcpBrightness = 0x10, VcpContrast = 0x12, VcpEyeSaver = 0x0A;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        readonly DdcWorker worker;
        readonly Func<Settings> getSettings;
        readonly float k; // DPI scale
        Theme theme;

        readonly Label title, status, brightLabel, brightValue, contrastLabel, contrastValue, eyeLabel, hint;
        readonly FlatButton switchButton;
        readonly FlatSlider bright, contrast;
        readonly Segmented eye;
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
            Text = "Screen Swap";
            Font = new Font("Segoe UI", 9f);

            title = NewLabel("Screen Swap", new Font("Segoe UI Semibold", 11f));
            status = NewLabel("", Font);
            switchButton = new FlatButton { Text = "Switch", Font = new Font("Segoe UI Semibold", 9.5f) };
            switchButton.Click += delegate
            {
                Hide();
                var h = SwitchRequested;
                if (h != null) h(this, EventArgs.Empty);
            };

            brightLabel = NewLabel("Brightness", Font);
            brightValue = NewLabel("", Font);
            brightValue.TextAlign = ContentAlignment.MiddleRight;
            bright = new FlatSlider();
            bright.UserChanged += delegate { brightValue.Text = bright.Value.ToString(); worker.Write(VcpBrightness, bright.Value); };

            contrastLabel = NewLabel("Contrast", Font);
            contrastValue = NewLabel("", Font);
            contrastValue.TextAlign = ContentAlignment.MiddleRight;
            contrast = new FlatSlider();
            contrast.UserChanged += delegate { contrastValue.Text = contrast.Value.ToString(); worker.Write(VcpContrast, contrast.Value); };

            eyeLabel = NewLabel("Eye Saver", Font);
            eye = new Segmented { Items = new[] { "Off", "Low", "High" }, Font = Font };
            eye.UserChanged += delegate { OnEyeSaverChanged(eye.SelectedIndex); };

            hint = NewLabel("", new Font("Segoe UI", 8.25f));

            Controls.AddRange(new Control[] { title, status, switchButton, brightLabel, brightValue, bright,
                                              contrastLabel, contrastValue, contrast, eyeLabel, eye, hint });
            DoLayout();
            SetControlsEnabled(false);
        }

        static Label NewLabel(string text, Font font)
        {
            return new Label { Text = text, Font = font, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        }

        int P(float v) { return (int)Math.Round(v * k); }

        void DoLayout()
        {
            int w = 320, pad = 16, inner = w - pad * 2;
            ClientSize = new Size(P(w), P(330));
            title.Bounds = new Rectangle(P(pad), P(12), P(inner), P(24));
            status.Bounds = new Rectangle(P(pad), P(36), P(inner), P(20));
            switchButton.Bounds = new Rectangle(P(pad), P(64), P(inner), P(36));

            brightLabel.Bounds = new Rectangle(P(pad), P(116), P(inner / 2), P(20));
            brightValue.Bounds = new Rectangle(P(pad + inner / 2), P(116), P(inner / 2), P(20));
            bright.Bounds = new Rectangle(P(pad - 6), P(136), P(inner + 12), P(28));

            contrastLabel.Bounds = new Rectangle(P(pad), P(172), P(inner / 2), P(20));
            contrastValue.Bounds = new Rectangle(P(pad + inner / 2), P(172), P(inner / 2), P(20));
            contrast.Bounds = new Rectangle(P(pad - 6), P(192), P(inner + 12), P(28));

            eyeLabel.Bounds = new Rectangle(P(pad), P(228), P(inner), P(20));
            eye.Bounds = new Rectangle(P(pad), P(250), P(inner), P(34));

            hint.Bounds = new Rectangle(P(pad), P(296), P(inner), P(20));
        }

        void ApplyTheme()
        {
            theme = Theme.Current();
            BackColor = theme.Back;
            foreach (Control c in Controls)
            {
                c.BackColor = theme.Back;
                c.ForeColor = theme.Text;
                var tc = c as ThemedControl;
                if (tc != null) { tc.Theme = theme; tc.UiScale = k; tc.Invalidate(); }
            }
            status.ForeColor = theme.SubText;
            hint.ForeColor = theme.SubText;
            brightValue.ForeColor = theme.SubText;
            contrastValue.ForeColor = theme.SubText;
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
            int x = Math.Max(wa.Left + m, Math.Min(anchor.X - Width / 2, wa.Right - Width - m));
            int y = anchor.Y > wa.Top + wa.Height / 2 ? wa.Bottom - Height - m : wa.Top + m;
            Location = new Point(x, y);
            Show();
            Activate();
            SetForegroundWindow(Handle);
            RefreshFromMonitor();
        }

        public void RefreshFromMonitor()
        {
            int gen = ++readGeneration;
            status.Text = "Reading the monitor...";
            worker.Run(() =>
            {
                var values = Ddc.ReadMany(VcpInput, VcpBrightness, VcpContrast, VcpEyeSaver);
                OnUi(() => { if (gen == readGeneration) Apply(values); });
            });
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
                status.Text = "The monitor is showing the other PC";
                switchButton.Text = "Bring the screen here";
                switchButton.Enabled = s.ThisPcInput >= 0;
                SetControlsEnabled(false);
                brightValue.Text = contrastValue.Text = "";
                return;
            }

            int input = v[VcpInput][0] & 0xFF;
            status.Text = input == s.ThisPcInput ? "Showing this PC  ·  " + s.LabelFor(input) : "Showing " + s.LabelFor(input);
            int target = input == s.InputA ? s.InputB : s.InputA;
            switchButton.Text = "Switch to " + s.LabelFor(target);
            switchButton.Enabled = true;

            ApplySlider(v, VcpBrightness, bright, brightValue);
            ApplySlider(v, VcpContrast, contrast, contrastValue);

            int[] e;
            if (v.TryGetValue(VcpEyeSaver, out e) && e[1] > 0)
            {
                eye.Items = EyeSaverLabels(e[1]);
                eye.SelectedIndex = e[0] <= e[1] ? e[0] : -1;
                eye.Enabled = true;
            }
            else
            {
                eye.Enabled = false;
            }
        }

        static string[] EyeSaverLabels(int max)
        {
            if (max == 2) return new[] { "Off", "Low", "High" };
            var labels = new string[max + 1];
            labels[0] = "Off";
            for (int i = 1; i <= max; i++) labels[i] = i.ToString();
            return labels;
        }

        void ApplySlider(Dictionary<byte, int[]> v, byte code, FlatSlider slider, Label valueLabel)
        {
            int[] r;
            if (!v.TryGetValue(code, out r) || r[1] <= 0)
            {
                slider.Enabled = false;
                valueLabel.Text = "Not available";
                return;
            }
            if (r[0] > r[1])
            {
                // Samsung reports an out-of-range value (253) while a setting is greyed out, e.g. by Eye Saver.
                slider.Enabled = false;
                valueLabel.Text = code == VcpBrightness ? "Locked by Eye Saver" : "Locked";
                return;
            }
            slider.Maximum = r[1];
            slider.Value = r[0];
            slider.Enabled = true;
            valueLabel.Text = r[0].ToString();
        }

        void OnEyeSaverChanged(int level)
        {
            worker.Write(VcpEyeSaver, level);
            // Eye Saver locks/unlocks brightness: re-read it once the monitor has applied the change.
            worker.Run(() =>
            {
                Thread.Sleep(600);
                var values = Ddc.ReadMany(VcpBrightness);
                OnUi(() => ApplySlider(values, VcpBrightness, bright, brightValue));
            });
        }

        void SetControlsEnabled(bool enabled)
        {
            bright.Enabled = contrast.Enabled = eye.Enabled = enabled;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Hide();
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
