using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    /// <summary>Button that shows the selected option and opens a themed list of options.</summary>
    class Dropdown : ThemedControl
    {
        string[] items = new string[0];
        int selected = -1;
        bool hover;
        readonly ContextMenuStrip menu = new ContextMenuStrip();

        public event EventHandler UserChanged;

        /// <summary>Text shown when no option is selected (e.g. while locked).</summary>
        public string Placeholder = "";

        public Dropdown()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
        }

        public string[] Items { get { return items; } set { items = value ?? new string[0]; Invalidate(); } }
        public int SelectedIndex { get { return selected; } set { selected = value; Invalidate(); } }
        public bool IsOpen { get { return menu.Visible; } }

        /// <summary>The pop-up list (exposed so the parent window can react when it closes).</summary>
        public ContextMenuStrip Menu { get { return menu; } }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Enabled) Open();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down)) Open();
        }

        void Open()
        {
            menu.Items.Clear();
            menu.Renderer = new ThemedMenuRenderer(Theme);
            menu.BackColor = Theme.Surface;
            menu.Font = Font;
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(items[i]) { Checked = i == selected, ForeColor = Theme.Text };
                item.Click += delegate { Choose(index); };
                menu.Items.Add(item);
            }
            menu.MinimumSize = menu.MaximumSize = new Size(Width, 0);
            // Rows are only as wide as their text: stretch them so the highlight covers the whole row.
            foreach (ToolStripItem item in menu.Items)
            {
                int height = item.GetPreferredSize(Size.Empty).Height;
                item.AutoSize = false;
                item.Size = new Size(Width - 2, height); // minus the menu's border
            }
            menu.Show(this, new Point(0, Height + (int)S(2)));
        }

        void Choose(int index)
        {
            if (index == selected) return;
            selected = index;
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
                using (var b = new SolidBrush(hover && Enabled ? Theme.SurfaceHover : Theme.Surface)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            string text = selected >= 0 && selected < items.Length ? items[selected] : Placeholder;
            var textRect = new Rectangle((int)S(12), 0, Width - (int)S(36), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.Text : Theme.Disabled,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            // Chevron
            float cx = Width - S(18), cy = Height / 2f, w = S(4);
            using (var pen = new Pen(Enabled ? Theme.SubText : Theme.Disabled, Math.Max(1f, S(1.5f))))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new[] { new PointF(cx - w, cy - w / 2), new PointF(cx, cy + w / 2), new PointF(cx + w, cy - w / 2) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Menu renderer using the panel's theme colors (dark or light).</summary>
    class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        readonly Theme theme;

        public ThemedMenuRenderer(Theme theme) : base(new ThemedColors(theme))
        {
            this.theme = theme;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? theme.Text : theme.Disabled;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using (var pen = new Pen(theme.Accent, Math.Max(1.5f, r.Height / 8f)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new[] {
                    new PointF(r.Left + r.Width * 0.2f, r.Top + r.Height * 0.55f),
                    new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.75f),
                    new PointF(r.Left + r.Width * 0.8f, r.Top + r.Height * 0.3f) });
            }
        }

        class ThemedColors : ProfessionalColorTable
        {
            readonly Theme t;
            public ThemedColors(Theme t) { this.t = t; UseSystemColors = false; }
            public override Color ToolStripDropDownBackground { get { return t.Surface; } }
            public override Color MenuBorder { get { return t.Border; } }
            public override Color MenuItemBorder { get { return t.SurfaceHover; } }
            public override Color MenuItemSelected { get { return t.SurfaceHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return t.SurfaceHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return t.SurfaceHover; } }
            public override Color ImageMarginGradientBegin { get { return t.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return t.Surface; } }
            public override Color ImageMarginGradientEnd { get { return t.Surface; } }
            public override Color CheckBackground { get { return t.Surface; } }
            public override Color CheckSelectedBackground { get { return t.SurfaceHover; } }
            public override Color CheckPressedBackground { get { return t.SurfaceHover; } }
            public override Color SeparatorDark { get { return t.Border; } }
            public override Color SeparatorLight { get { return t.Border; } }
        }
    }
}
