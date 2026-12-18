// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class Pulse
{
    static Color C(int v)
    {
        return Color.FromArgb(v, v, v);
    }

    static void Fill(Graphics g, GraphicsPath p, int a, int b, float angle)
    {
        p.CloseFigure();
        using (var brush = new LinearGradientBrush(p.GetBounds(), C(a), C(b), angle))
            g.FillPath(brush, p);
    }

    static void Art(Graphics g, bool tiny)
    {
        var p = new GraphicsPath();
        p.AddBezier(50, 2, 89, 2, 98, 11, 98, 50);
        p.AddBezier(98, 50, 98, 89, 89, 98, 50, 98);
        p.AddBezier(50, 98, 11, 98, 2, 89, 2, 50);
        p.AddBezier(2, 50, 2, 11, 11, 2, 50, 2);
        Fill(g, p, 61, 9, 72);
        using (var rim = new Pen(C(118), tiny ? 3 : 1))
            g.DrawPath(rim, p);
        {
            for (int j = 0; j < 3; j++)
            {
                float x = 29 + 21 * j, y = new float[]
                {
                    56,
                    47,
                    43
                }[j], h = new float[]
                {
                    27,
                    54,
                    32
                }[j];
                var q = g.Save();
                g.TranslateTransform(x, y);
                g.RotateTransform(19);
                using (var pen = new Pen(C(j == 0 ? 192 : j == 1 ? 255 : 215), tiny ? 14 : 12))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, 0, -h / 2, 0, h / 2);
                }

                g.Restore(q);
            }
        }

        p.Dispose();
    }

    static Bitmap Render(int n)
    {
        using (var big = new Bitmap(n * 6, n * 6))
        {
            using (var g = Graphics.FromImage(big))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(n * .06f, n * .06f);
                Art(g, n <= 24);
            }

            var small = new Bitmap(n, n);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(big, 0, 0, n, n);
            }

            return small;
        }
    }

    public static void Main()
    {
        int[] sizes =
        {
            16,
            20,
            24,
            32,
            40,
            48,
            64,
            96,
            128,
            256
        };
        using (var f = new BinaryWriter(File.Create("PowerModes.ico")))
        {
            f.Write((ushort)0);
            f.Write((ushort)1);
            f.Write((ushort)sizes.Length);
            int at = 6 + 16 * sizes.Length;
            foreach (int n in sizes)
                using (var bmp = Render(n))
                using (var m = new MemoryStream())
                {
                    if (n > 64)
                        bmp.Save(m, ImageFormat.Png);
                    else
                    {
                        var w = new BinaryWriter(m);
                        w.Write(40);
                        w.Write(n);
                        w.Write(n * 2);
                        w.Write((ushort)1);
                        w.Write((ushort)32);
                        w.Write(new byte[24]);
                        for (int y = n - 1; y >= 0; y--)
                            for (int x = 0; x < n; x++)
                                w.Write(bmp.GetPixel(x, y).ToArgb());
                        w.Write(new byte[n * ((n + 31) / 32) * 4]);
                    }

                    if (n == 128 || n == 16 || n == 48)
                        bmp.Save("Pulse" + n + ".png", ImageFormat.Png);
                    f.Write((byte)n);
                    f.Write((byte)n);
                    f.Write((ushort)0);
                    f.Write((ushort)1);
                    f.Write((ushort)32);
                    f.Write((int)m.Length);
                    f.Write(at);
                    long back = f.BaseStream.Position;
                    f.BaseStream.Position = at;
                    f.Write(m.ToArray());
                    at += (int)m.Length;
                    f.BaseStream.Position = back;
                }
        }
    }
}
