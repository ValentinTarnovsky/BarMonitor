using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using BarMonitor.Ui;

namespace BarMonitor.Tools
{
    /// <summary>
    /// Writes the application icon: the three gauges on a dark rounded tile, as a multi-size ICO, and
    /// the same picture as a PNG logo. Built by build.ps1 with src\Ui\BarsGlyph.cs only.
    /// Usage: IconGen.exe &lt;path to .ico&gt; &lt;path to .png&gt;
    /// </summary>
    public static class IconGen
    {
        private const int LogoSize = 256;
        private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        private static readonly double[] Levels = { 45, 70, 90 };

        public static int Main(string[] args)
        {
            if (args == null || args.Length != 2)
            {
                Console.Error.WriteLine("Usage: IconGen.exe <path to .ico> <path to .png>");
                return 2;
            }
            try
            {
                List<byte[]> images = new List<byte[]>();
                foreach (int size in Sizes) images.Add(RenderPng(size));
                File.WriteAllBytes(args[0], BuildIco(images));
                File.WriteAllBytes(args[1], RenderPng(LogoSize));
                using (Icon icon = new Icon(args[0], 32, 32))
                {
                    if (icon.Width != 32) throw new InvalidDataException("The icon has no usable 32 px frame.");
                }
                Console.WriteLine("Icon written: " + args[0]);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("IconGen failed: " + ex);
                return 1;
            }
        }

        private static byte[] RenderPng(int size)
        {
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (MemoryStream ms = new MemoryStream())
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float d = size * 0.4f;
                    using (GraphicsPath tile = new GraphicsPath())
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 0x24, 0x24, 0x28)))
                    {
                        tile.AddArc(0, 0, d, d, 180, 90);
                        tile.AddArc(size - d, 0, d, d, 270, 90);
                        tile.AddArc(size - d, size - d, d, d, 0, 90);
                        tile.AddArc(0, size - d, d, d, 90, 90);
                        tile.CloseFigure();
                        g.FillPath(b, tile);
                    }
                    int pad = (int)Math.Round(size * 0.2, MidpointRounding.AwayFromZero);
                    Rectangle area = new Rectangle(pad, pad, size - 2 * pad, size - 2 * pad);
                    int[] fill = new int[Levels.Length];
                    for (int i = 0; i < fill.Length; i++) fill[i] = BarsGlyph.FillHeight(Levels[i], area.Height);
                    BarsGlyph.Draw(g, area, fill);
                }
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        /// <summary>PNG frames, which every Windows version since Vista reads.</summary>
        private static byte[] BuildIco(List<byte[]> images)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write((ushort)0);              // reserved
                w.Write((ushort)1);              // type: icon
                w.Write((ushort)images.Count);
                int offset = 6 + 16 * images.Count;
                for (int i = 0; i < images.Count; i++)
                {
                    byte dim = (byte)(Sizes[i] >= 256 ? 0 : Sizes[i]);
                    w.Write(dim);                // width (0 = 256)
                    w.Write(dim);                // height
                    w.Write((byte)0);            // palette colors
                    w.Write((byte)0);            // reserved
                    w.Write((ushort)1);          // planes
                    w.Write((ushort)32);         // bits per pixel
                    w.Write(images[i].Length);
                    w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) w.Write(image);
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
