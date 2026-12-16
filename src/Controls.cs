using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EssentialS3Osd
{
    /// <summary>Colors that follow the Windows light/dark setting.</summary>
    class Theme
    {
        public Color Back, Surface, SurfaceHover, Border, Text, SubText, Accent, AccentHover, AccentText, Track, Disabled;

        public static Theme Current()
        {
            bool light = false;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = key == null ? null : key.GetValue("SystemUsesLightTheme");
                    light = v is int && (int)v != 0;
                }
            }
            catch (Exception) { }

            if (light)
                return new Theme
                {
                    Back = Color.FromArgb(243, 243, 243), Surface = Color.White, SurfaceHover = Color.FromArgb(234, 234, 234),
                    Border = Color.FromArgb(218, 218, 218), Text = Color.FromArgb(27, 27, 27), SubText = Color.FromArgb(96, 96, 96),
                    Accent = Color.FromArgb(37, 99, 235), AccentHover = Color.FromArgb(29, 78, 216), AccentText = Color.White,
                    Track = Color.FromArgb(196, 196, 196), Disabled = Color.FromArgb(160, 160, 160)
                };
            return new Theme
            {
                Back = Color.FromArgb(32, 32, 32), Surface = Color.FromArgb(45, 45, 45), SurfaceHover = Color.FromArgb(56, 56, 56),
                Border = Color.FromArgb(60, 60, 60), Text = Color.White, SubText = Color.FromArgb(166, 166, 166),
                Accent = Color.FromArgb(59, 130, 246), AccentHover = Color.FromArgb(96, 155, 250), AccentText = Color.White,
                Track = Color.FromArgb(95, 95, 95), Disabled = Color.FromArgb(110, 110, 110)
            };
        }
    }

    static class Shapes
    {
        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Base for the owner-drawn controls: double buffered, themed.</summary>
    abstract class ThemedControl : Control
    {
        public Theme Theme;
        public float UiScale = 1f;

        protected ThemedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected float S(float v) { return v * UiScale; }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    }

    /// <summary>Windows 11 style slider.</summary>
    class FlatSlider : ThemedControl
    {
        const int minimum = 0;
        int maximum = 100, value;
        bool dragging, hover;

        /// <summary>Raised when the user moves the slider (not when Value is set from code).</summary>
        public event EventHandler UserChanged;

        public FlatSlider() { SetStyle(ControlStyles.Selectable, true); TabStop = true; }

        public int Maximum { get { return maximum; } set { maximum = Math.Max(minimum + 1, value); Value = this.value; Invalidate(); } }
        public int Value
        {
            get { return value; }
            set { this.value = Math.Max(minimum, Math.Min(maximum, value)); Invalidate(); }
        }

        void SetFromUser(int v)
        {
            v = Math.Max(minimum, Math.Min(maximum, v));
            if (v == value) return;
            value = v;
            Invalidate();
            var h = UserChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        float TrackLeft { get { return S(10); } }
        float TrackRight { get { return Width - S(10); } }

        int ValueAt(int x)
        {
            float t = (x - TrackLeft) / Math.Max(1f, TrackRight - TrackLeft);
            return (int)Math.Round(minimum + t * (maximum - minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            dragging = true;
            Capture = true;
            SetFromUser(ValueAt(e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetFromUser(ValueAt(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Enabled) SetFromUser(value + Math.Sign(e.Delta));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) SetFromUser(value - 1);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) SetFromUser(value + 1);
            else if (e.KeyCode == Keys.PageDown) SetFromUser(value - 5);
            else if (e.KeyCode == Keys.PageUp) SetFromUser(value + 5);
            else if (e.KeyCode == Keys.Home) SetFromUser(minimum);
            else if (e.KeyCode == Keys.End) SetFromUser(maximum);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cy = Height / 2f, th = S(4);
            float t = (value - minimum) / (float)(maximum - minimum);
            float x = TrackLeft + t * (TrackRight - TrackLeft);
            Color fill = Enabled ? Theme.Accent : Theme.Disabled;

            using (var p = Shapes.Rounded(new RectangleF(TrackLeft, cy - th / 2, TrackRight - TrackLeft, th), th / 2))
            using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            if (x > TrackLeft)
                using (var p = Shapes.Rounded(new RectangleF(TrackLeft, cy - th / 2, x - TrackLeft, th), th / 2))
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);

            float outer = S(10), inner = Enabled && (hover || dragging || Focused) ? S(7) : S(5.5f);
            if (dragging) inner = S(5);
            using (var b = new SolidBrush(Theme.Surface)) g.FillEllipse(b, x - outer, cy - outer, outer * 2, outer * 2);
            using (var pen = new Pen(Theme.Border, 1)) g.DrawEllipse(pen, x - outer, cy - outer, outer * 2, outer * 2);
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, x - inner, cy - inner, inner * 2, inner * 2);
        }
    }

    /// <summary>Row of mutually exclusive options (e.g. Off / Low / High).</summary>
    class Segmented : ThemedControl
    {
        string[] items = new string[0];
        int selected = -1, hoverIndex = -1;

        public event EventHandler UserChanged;

        public string[] Items { get { return items; } set { items = value ?? new string[0]; Invalidate(); } }
        public int SelectedIndex { get { return selected; } set { selected = value; Invalidate(); } }

        int IndexAt(int x)
        {
            if (items.Length == 0) return -1;
            return Math.Max(0, Math.Min(items.Length - 1, x * items.Length / Math.Max(1, Width)));
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = IndexAt(e.X); if (i != hoverIndex) { hoverIndex = i; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverIndex = -1; Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            int i = IndexAt(e.X);
            if (i < 0 || i == selected) return;
            selected = i;
            Invalidate();
            var h = UserChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var p = Shapes.Rounded(r, S(5)))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            if (items.Length == 0) return;
            float w = (Width - 1) / (float)items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var cell = new RectangleF(0.5f + i * w, 0.5f, w, Height - 1);
                bool isSel = i == selected;
                if (isSel || (i == hoverIndex && Enabled))
                {
                    var inset = RectangleF.Inflate(cell, -S(3), -S(3));
                    Color c = isSel ? (Enabled ? Theme.Accent : Theme.Disabled) : Theme.SurfaceHover;
                    using (var p = Shapes.Rounded(inset, S(4)))
                    using (var b = new SolidBrush(c)) g.FillPath(b, p);
                }
                Color tc = isSel ? Theme.AccentText : (Enabled ? Theme.Text : Theme.Disabled);
                TextRenderer.DrawText(g, items[i], Font, Rectangle.Round(cell), tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    /// <summary>Rounded accent button.</summary>
    class FlatButton : ThemedControl
    {
        bool hover, pressed;

        public FlatButton() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = !Enabled ? Theme.Disabled : (hover && !pressed ? Theme.AccentHover : Theme.Accent);
            using (var p = Shapes.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), S(5)))
            using (var b = new SolidBrush(c)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Theme.AccentText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }
}
