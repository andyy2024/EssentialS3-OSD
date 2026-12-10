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

    static void Arrow(Graphics g, Brush brush, float x1, float x2, float y, float thick, float head)
    {
        // Shaft from x1 toward x2, head at x2.
        float dir = Math.Sign(x2 - x1);
        float shaftEnd = x2 - dir * head;
        g.FillRectangle(brush, Math.Min(x1, shaftEnd), y - thick / 2, Math.Abs(shaftEnd - x1), thick);
        g.FillPolygon(brush, new[] {
            new PointF(x2, y),
            new PointF(shaftEnd, y - head * 0.9f),
            new PointF(shaftEnd, y + head * 0.9f) });
    }

    public static Bitmap Draw(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            // Background: blue rounded square with a soft vertical gradient.
            var bg = new RectangleF(0, 0, s, s);
            using (var path = Rounded(bg, s * 0.22f))
            using (var grad = new LinearGradientBrush(new PointF(0, 0), new PointF(0, s),
                       Color.FromArgb(59, 130, 246), Color.FromArgb(29, 78, 216)))
                g.FillPath(grad, path);

            // Monitor: white screen + stand.
            var screen = new RectangleF(s * 0.16f, s * 0.20f, s * 0.68f, s * 0.46f);
            using (var white = new SolidBrush(Color.White))
            {
                using (var sp = Rounded(screen, s * 0.06f)) g.FillPath(white, sp);
                g.FillRectangle(white, s * 0.455f, screen.Bottom - 1, s * 0.09f, s * 0.11f);
                using (var bp = Rounded(new RectangleF(s * 0.32f, s * 0.75f, s * 0.36f, s * 0.07f), s * 0.03f))
                    g.FillPath(white, bp);
            }

            // Swap arrows inside the screen.
            using (var blue = new SolidBrush(Color.FromArgb(29, 78, 216)))
            {
                float thick = Math.Max(1.2f, s * 0.055f);
                float head = Math.Max(2f, s * 0.085f);
                float left = screen.X + screen.Width * 0.17f, right = screen.Right - screen.Width * 0.17f;
                Arrow(g, blue, left, right, screen.Y + screen.Height * 0.33f, thick, head);
                Arrow(g, blue, right, left, screen.Y + screen.Height * 0.70f, thick, head);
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
$g.Dispose(); $strip.Save((Join-Path $env:TEMP 'screenswap-icon-strip.png')); $strip.Dispose()
Write-Host "Wrote $assets\icon.ico"
