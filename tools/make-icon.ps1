# Generates assets\icon.ico (16-256 px, PNG-compressed) and assets\icon.png (256 px preview).
#   powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IconArt
{
    static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Slider line with a knob; a white ring separates the knob from the line.
    static void Slider(Graphics g, Brush color, float x1, float x2, float y, float at, float thick, float knob, float ring)
    {
        using (var line = Rounded(new RectangleF(x1, y - thick / 2, x2 - x1, thick), thick / 2)) g.FillPath(color, line);
        float cx = x1 + (x2 - x1) * at, r = knob + ring;
        g.FillEllipse(Brushes.White, cx - r, y - r, r * 2, r * 2);
        g.FillEllipse(color, cx - knob, y - knob, knob * 2, knob * 2);
    }

    public static Bitmap Draw(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            // Background: rounded square, light blue to deep blue.
            var bg = new RectangleF(0, 0, s, s);
            using (var path = Rounded(bg, s * 0.22f))
            using (var grad = new LinearGradientBrush(new PointF(0, -1), new PointF(0, s + 1),
                       Color.FromArgb(56, 189, 248), Color.FromArgb(37, 64, 220)))
                g.FillPath(grad, path);

            // Monitor: white screen + stand.
            var screen = new RectangleF(s * 0.14f, s * 0.18f, s * 0.72f, s * 0.52f);
            using (var white = new SolidBrush(Color.White))
            {
                using (var sp = Rounded(screen, s * 0.08f)) g.FillPath(white, sp);
                g.FillRectangle(white, s * 0.45f, screen.Bottom - 1, s * 0.10f, s * 0.10f);
                using (var bp = Rounded(new RectangleF(s * 0.32f, s * 0.77f, s * 0.36f, s * 0.065f), s * 0.03f))
                    g.FillPath(white, bp);
            }

            // Two sliders on the screen.
            using (var blue = new SolidBrush(Color.FromArgb(29, 78, 216)))
            {
                float thick = Math.Max(1.2f, s * 0.055f), knob = Math.Max(1.8f, s * 0.065f), ring = s * 0.022f;
                Slider(g, blue, s * 0.24f, s * 0.76f, s * 0.34f, 0.68f, thick, knob, ring);
                Slider(g, blue, s * 0.24f, s * 0.76f, s * 0.54f, 0.30f, thick, knob, ring);
            }
        }
        return bmp;
    }

    public static void WriteIco(string path, int[] sizes)
    {
        var images = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (var bmp = Draw(sizes[i]))
            using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); images[i] = ms.ToArray(); }

        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (var img in images) w.Write(img);
        }
    }
}
"@
$assets = Join-Path (Split-Path $PSScriptRoot -Parent) 'assets'
New-Item -ItemType Directory -Force $assets | Out-Null
[IconArt]::WriteIco((Join-Path $assets 'icon.ico'), [int[]](16, 20, 24, 32, 40, 48, 64, 128, 256))
$png = [IconArt]::Draw(256); $png.Save((Join-Path $assets 'icon.png')); $png.Dispose()
# Preview strip of small sizes, for checking legibility.
$strip = New-Object System.Drawing.Bitmap 200, 64
$g = [System.Drawing.Graphics]::FromImage($strip); $g.Clear([System.Drawing.Color]::FromArgb(32,32,32))
$x = 4; foreach ($s in 16, 24, 32, 48) { $b = [IconArt]::Draw($s); $g.DrawImage($b, $x, 4, $s, $s); $b.Dispose(); $x += $s + 8 }
$g.Dispose(); $strip.Save((Join-Path $env:TEMP 'monitor-control-panel-icon-strip.png')); $strip.Dispose()
Write-Host "Wrote $assets\icon.ico"
