using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    /// <summary>Small circle in the accent color that opens the list of colors and light/dark modes.</summary>
    class ThemeDot : ThemedControl
    {
        static readonly string[] ModeNames = { "Same as Windows", "Light", "Dark" };
        static readonly string[] ModeValues = { "auto", "light", "dark" };

        readonly ContextMenuStrip menu = new ContextMenuStrip();
        bool hover;

        public string Mode = "auto", ColorName = "Blue";

        /// <summary>Raised when the user picks a color or a mode (already stored in the fields above).</summary>
        public event EventHandler UserChanged;

        public ContextMenuStrip Menu { get { return menu; } }
        public bool IsOpen { get { return menu.Visible; } }

        public ThemeDot()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = Lang.T("Theme and color");
            menu.ShowImageMargin = true;
            menu.ShowCheckMargin = true;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Open(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down) Open();
        }

        void Open()
        {
            ClearMenu();
            menu.Renderer = new ThemedMenuRenderer(Theme);
            menu.BackColor = Theme.Surface;
            menu.Font = Font;
            for (int i = 0; i < Theme.ColorNames.Length; i++)
            {
                string name = Theme.ColorNames[i];
                Add(Lang.T(name), Swatch(Theme.Swatch(i)), i == Theme.ColorIndex(ColorName), () => ColorName = name);
            }
            menu.Items.Add(new ToolStripSeparator());
            int mode = Math.Max(0, Array.FindIndex(ModeValues, v => v.Equals(Mode, StringComparison.OrdinalIgnoreCase)));
            for (int i = 0; i < ModeNames.Length; i++)
            {
                string value = ModeValues[i];
                Add(Lang.T(ModeNames[i]), null, i == mode, () => Mode = value);
            }
            menu.Show(this, new Point(Width, Height + (int)S(4)), ToolStripDropDownDirection.BelowLeft);
        }

        void Add(string text, Image image, bool selected, MethodInvoker choose)
        {
            var item = new ToolStripMenuItem(text, image) { Checked = selected, ForeColor = Theme.Text };
            item.Click += delegate
            {
                choose();
                var h = UserChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            menu.Items.Add(item);
        }

        static Image Swatch(Color color)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            using (var b = new SolidBrush(color))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(b, 2, 2, 12, 12);
            }
            return bmp;
        }

        void ClearMenu()
        {
            foreach (ToolStripItem item in menu.Items)
                if (item.Image != null) item.Image.Dispose();
            menu.Items.Clear();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = Width / 2f, cy = Height / 2f, r = S(7);
            using (var b = new SolidBrush(hover ? Theme.AccentHover : Theme.Accent)) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
            if (!hover && !Focused) return;
            r += S(2.5f);
            using (var pen = new Pen(Theme.SubText, Math.Max(1f, S(1)))) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ClearMenu(); menu.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
