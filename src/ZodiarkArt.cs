using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;

namespace Zodiark
{
    /// <summary>
    /// The Zodiark art shared by the launcher and the manager: emblem, program icon, README banner and
    /// installer pictures. All of it is drawn here, so no image file is needed. It uses nothing from the
    /// rest of the program and builds with the .NET Framework's own compiler. Keep the file the same in
    /// both programs.
    /// </summary>
    internal static class ZodiarkArt
    {
        private struct Pair
        {
            public readonly Color Top, Bottom;
            public Pair(int top, int bottom) { Top = Solid(top); Bottom = Solid(bottom); }
            public Pair(Color top, Color bottom) { Top = top; Bottom = bottom; }
        }

        private static Color Solid(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

        // Violet with silver. Each pair is the top and the bottom of a gradient.
        private static readonly Pair VioletOnDark = new Pair(0xE0CFFB, 0x9A70DA), VioletOnLight = new Pair(0x6A469A, 0x351C52);
        private static readonly Pair SilverOnDark = new Pair(0xFFFFFF, 0xB4BAC9), SilverOnLight = new Pair(0x5A6072, 0x2B2F3B);
        private static readonly Pair PartOnDark = new Pair(0xC2C7D4, 0xA3A9B9), PartOnLight = new Pair(0x767C8E, 0x646A7B);
        private static readonly Pair LauncherTile = new Pair(0x140D24, 0x38245A), LauncherEmblem = new Pair(0xE6D8FD, 0xA57BE0);
        private static readonly Pair ManagerTile = new Pair(0xFAFBFD, 0xB9BECC), ManagerEmblem = new Pair(0x5B3A86, 0x2A163F);
        private static readonly Color LauncherRim = Solid(0xC5CAD6), ManagerRim = Solid(0x9AA0B0);
        private static readonly Color HaloColour = Solid(0x8A70D8), HaloEdge = Solid(0xE2DCF6);

        /// <summary>The colours of the name in the window's head: top and bottom of its gradient, and of the second word.</summary>
        public static Color NameTop { get { return SilverOnDark.Top; } }
        public static Color NameBottom { get { return SilverOnDark.Bottom; } }
        public static Color PartTop { get { return PartOnDark.Top; } }
        public static Color PartBottom { get { return PartOnDark.Bottom; } }

        // The emblem on a field of 240 x 280, mirrored at x = 120. The rings are added as circles.
        private const string BoldShape =
            "M166 124C190 150 233 138 231 96C229 60 199 46 187 10C184 44 200 64 198 84C196 102 182 109 166 107Z M74 " +
            "124C50 150 7 138 9 96C11 60 41 46 53 10C56 44 40 64 42 84C44 102 58 109 74 107Z M81.85 150.17L150.42 " +
            "108.97L159.43 112.31L158.15 121.83L89.58 163.03L80.57 159.69Z M138.93 138.62L158.15 150.17L159.43 " +
            "159.69L150.42 163.03L124.37 147.37Z M115.63 124.63L89.58 108.97L80.57 112.31L81.85 121.83L101.07 133.38Z " +
            "M120 124L99 111L108 104L120 108L132 104L141 111Z M120 149L142 163L147 183L120 189L93 183L98 163Z M95 189L120" +
            " 195L145 189L141.15 201.79L120 207.79L98.85 201.79Z M100.21 206.29L120 212.29L139.79 206.29L136.29 " +
            "217.93L120 223.93L103.71 217.93Z M105.07 222.43L120 228.43L134.93 222.43L131.77 232.92L120 238.92L108.23 " +
            "232.92Z M109.58 237.42L120 243.42L130.42 237.42L120 272Z";
        private const string SmallShape =
            "M136 176C200 186 238 150 232 104C226 66 196 48 190 14C172 62 196 86 186 112C178 134 158 142 136 140Z M104 " +
            "176C40 186 2 150 8 104C14 66 44 48 50 14C68 62 44 86 54 112C62 134 82 142 104 140Z M92 194L120 202L148 " +
            "194L120 268Z";

        /// <summary>The emblem's outline, scaled to a height and centred. Below 40 pixels use the small one.</summary>
        public static GraphicsPath EmblemPath(PointF centre, float height, bool small)
        {
            GraphicsPath path = new GraphicsPath(FillMode.Alternate);
            AddShape(path, small ? SmallShape : BoldShape);
            float[,] rings = small ? new float[,] { { 82, 41 }, { 82, 19 } } : new float[,] { { 66, 33 }, { 66, 24 }, { 66, 14.5f }, { 66, 7 } };
            for (int i = 0; i < rings.GetLength(0); i++)
                path.AddEllipse(120 - rings[i, 1], rings[i, 0] - rings[i, 1], rings[i, 1] * 2, rings[i, 1] * 2);
            float k = height / 280f;
            using (Matrix place = new Matrix(k, 0, 0, k, centre.X - 120 * k, centre.Y - 140 * k))
                path.Transform(place);
            return path;
        }

        // Reads the few path commands used above: M, L, C and Z, with absolute numbers.
        private static void AddShape(GraphicsPath path, string shape)
        {
            PointF at = PointF.Empty;
            int i = 0;
            while (i < shape.Length)
            {
                char command = shape[i++];
                if (command == ' ') continue;
                if (command == 'Z') { path.CloseFigure(); continue; }
                int end = i;
                while (end < shape.Length && "MLCZ".IndexOf(shape[end]) < 0) end++;
                string[] parts = shape.Substring(i, end - i).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                i = end;
                float[] n = new float[parts.Length];
                for (int j = 0; j < n.Length; j++) n[j] = float.Parse(parts[j], CultureInfo.InvariantCulture);
                PointF to = new PointF(n[n.Length - 2], n[n.Length - 1]);
                if (command == 'M') path.StartFigure();
                else if (command == 'L') path.AddLine(at, to);
                else path.AddBezier(at, new PointF(n[0], n[1]), new PointF(n[2], n[3]), to);
                at = to;
            }
        }

        public static void DrawEmblem(Graphics g, PointF centre, float height, bool small, Color top, Color bottom)
        {
            using (GraphicsPath path = EmblemPath(centre, height, small))
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(centre.X - height, centre.Y - height / 2 - 1, height * 2, height + 2), top, bottom, LinearGradientMode.Vertical))
                g.FillPath(brush, path);
        }

        /// <summary>The program icon: a light emblem on violet for the launcher, a dark one on silver for the manager.</summary>
        public static Bitmap DrawIcon(int size, bool manager)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Prepare(g);
                g.Clear(Color.Transparent);
                // The rim sits on whole pixels, so it stays sharp at small sizes.
                float line = size < 40 ? 1f : size / 32f;
                float inset = (size < 40 ? 0f : (float)Math.Round(size * 0.03f)) + line / 2f;
                RectangleF square = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);
                bool small = size < 40;
                Pair tile = manager ? ManagerTile : LauncherTile, ink = manager ? ManagerEmblem : LauncherEmblem;
                using (GraphicsPath box = RoundedRectangle(square, size * 0.2f))
                {
                    using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(0, -1, size, size + 2), tile.Top, tile.Bottom, LinearGradientMode.Vertical))
                        g.FillPath(back, box);
                    if (!manager)
                    {
                        GraphicsState state = g.Save();
                        g.SetClip(box, CombineMode.Intersect);
                        Glow(g, new PointF(size * 0.5f, size * 0.38f), size * 0.5f, Color.FromArgb(80, ink.Bottom));
                        g.Restore(state);
                    }
                    if (small && !manager) ink = new Pair(ink.Top, Mix(ink.Top, ink.Bottom, 0.6f)); // brighter, so it holds at 16 pixels
                    DrawEmblem(g, new PointF(size / 2f, size / 2f), size * (size <= 20 ? 0.9f : 0.86f), small, ink.Top, ink.Bottom);
                    using (Pen rim = new Pen(manager ? ManagerRim : LauncherRim, line)) g.DrawPath(rim, box);
                }
            }
            return bitmap;
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>The icon as the bytes of an .ico file (PNG images at 16 to 256 pixels).</summary>
        public static byte[] IconBytes(bool manager)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int size in sizes)
                using (Bitmap bitmap = DrawIcon(size, manager))
                using (MemoryStream png = new MemoryStream())
                {
                    bitmap.Save(png, ImageFormat.Png);
                    images.Add(png.ToArray());
                }
            using (MemoryStream file = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(file))
            {
                w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte side = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(side); w.Write(side); w.Write((byte)0); w.Write((byte)0);
                    w.Write((ushort)1); w.Write((ushort)32); w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) w.Write(image);
                w.Flush();
                return file.ToArray();
            }
        }

        /// <summary>
        /// The repository banner: the emblem and the name beside it, on nothing. One picture for GitHub's light
        /// pages and one for its dark ones. Drawn at twice the size it is shown at (720 x 176).
        /// </summary>
        public static Bitmap DrawBanner(string part, bool forDarkPage)
        {
            const int W = 720, H = 176;
            Bitmap bitmap = new Bitmap(W * 2, H * 2, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Prepare(g);
                g.Clear(Color.Transparent);
                g.ScaleTransform(2, 2);
                Pair ink = forDarkPage ? VioletOnDark : VioletOnLight, name = forDarkPage ? SilverOnDark : SilverOnLight, second = forDarkPage ? PartOnDark : PartOnLight;
                DrawEmblem(g, new PointF(84, H / 2f), 172, false, ink.Top, ink.Bottom);
                DrawText(g, "ZODIARK", 100, 7, 190, 98, false, name.Top, name.Bottom);
                DrawText(g, part.ToUpperInvariant(), 40, 13, 193, 146, false, second.Top, second.Bottom);
            }
            return bitmap;
        }

        /// <summary>
        /// The ground of the window's head, at any size: night violet, and at the right the emblem before the
        /// dark moon. Returns the left edge of the moon's light, so other things can end before it.
        /// </summary>
        public static float DrawHeadGround(Graphics g, Rectangle area, bool withEmblem)
        {
            using (LinearGradientBrush sky = new LinearGradientBrush(new Rectangle(area.X, area.Y - 1, area.Width, area.Height + 2), Color.FromArgb(14, 10, 26), Color.FromArgb(36, 24, 60), LinearGradientMode.Vertical))
                g.FillRectangle(sky, area);
            if (!withEmblem) return area.Right;
            GraphicsState state = g.Save();
            Prepare(g);
            float radius = area.Height * 0.375f;
            PointF moon = new PointF(area.Right - area.Height * 0.62f, area.Top + area.Height / 2f);
            DrawDarkMoon(g, moon, radius);
            DrawEmblem(g, moon, radius * 1.64f, false, LauncherEmblem.Top, LauncherEmblem.Bottom);
            g.Restore(state);
            return moon.X - radius * 1.75f;
        }

        /// <summary>The launcher window's head, 150 pixels high at 100%: the ground with the emblem, the name and what it is for.</summary>
        public static void DrawHead(Graphics g, Rectangle area, string part)
        {
            DrawHeadGround(g, area, true);
            GraphicsState state = g.Save();
            Prepare(g);
            float k = area.Height / 150f, left = area.Left + 28 * k;
            DrawText(g, "ZODIARK", 52 * k, 5 * k, left, area.Top + 72 * k, false, SilverOnDark.Top, SilverOnDark.Bottom);
            DrawText(g, part.ToUpperInvariant(), 19 * k, 7 * k, left + 1.5f * k, area.Top + 98 * k, false, PartOnDark.Top, PartOnDark.Bottom);
            using (Font font = new Font("Segoe UI", 12.5f * k, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush muted = new SolidBrush(Color.FromArgb(170, 164, 188)))
                g.DrawString("for FINAL FANTASY XIV 1.23b", font, muted, left + 1.5f * k, area.Top + 110 * k, StringFormat.GenericTypographic);
            g.Restore(state);
        }

        /// <summary>The tall picture on the installer's first and last pages (164 x 314 at 100%): the emblem before a dark moon.</summary>
        public static Bitmap DrawWizardSide(int width, int height, string part)
        {
            Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            float k = width / 164f;
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Prepare(g);
                using (LinearGradientBrush sky = new LinearGradientBrush(new Rectangle(0, -1, width, height + 2), Color.FromArgb(12, 8, 24), Color.FromArgb(44, 28, 72), LinearGradientMode.Vertical))
                    g.FillRectangle(sky, 0, 0, width, height);
                PointF moon = new PointF(width / 2f, height * 0.36f);
                float radius = 62 * k;
                Random random = new Random(11);
                for (int i = 0; i < 70; i++)
                {
                    float x = (float)random.NextDouble() * width, y = (float)random.NextDouble() * height * 0.95f, r = (0.35f + (float)random.NextDouble() * 0.45f) * k;
                    int alpha = 50 + random.Next(130);
                    if (Math.Sqrt((x - moon.X) * (x - moon.X) + (y - moon.Y) * (y - moon.Y)) < radius + 8 * k || (y > height * 0.62f && y < height * 0.83f)) continue;
                    using (SolidBrush star = new SolidBrush(Color.FromArgb(alpha, 228, 220, 250))) g.FillEllipse(star, x - r, y - r, r * 2, r * 2);
                }
                DrawDarkMoon(g, moon, radius);
                DrawEmblem(g, new PointF(moon.X, moon.Y + 1 * k), 102 * k, false, VioletOnDark.Top, VioletOnDark.Bottom);
                DrawText(g, "ZODIARK", 25 * k, 2 * k, width / 2f, height * 0.725f, true, SilverOnDark.Top, SilverOnDark.Bottom);
                DrawText(g, part.ToUpperInvariant(), 12 * k, 3.4f * k, width / 2f, height * 0.725f + 21 * k, true, PartOnDark.Top, PartOnDark.Bottom);
            }
            return bitmap;
        }

        /// <summary>The small picture in the corner of the installer's inner pages: the icon on white.</summary>
        public static Bitmap DrawWizardSmall(int size, bool manager)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (Bitmap icon = DrawIcon(size, manager))
            {
                g.Clear(Color.White);
                g.DrawImage(icon, 0, 0, size, size);
            }
            return bitmap;
        }

        /// <summary>A black disc with light around its edge, brightest at the upper left.</summary>
        public static void DrawDarkMoon(Graphics g, PointF centre, float radius)
        {
            Halo(g, centre, radius, radius * 1.75f, Color.FromArgb(120, HaloColour));
            Halo(g, new PointF(centre.X - radius * 0.03f, centre.Y - radius * 0.035f), radius, radius * 1.16f, Color.FromArgb(235, HaloEdge));
            RectangleF disc = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(disc);
                using (PathGradientBrush dark = new PathGradientBrush(path))
                {
                    dark.CenterColor = Color.FromArgb(10, 6, 20);
                    dark.SurroundColors = new[] { Color.FromArgb(34, 20, 58) };
                    dark.FocusScales = new PointF(0.72f, 0.72f);
                    g.FillPath(dark, path);
                }
            }
        }

        // Light that starts at the edge of a disc and fades outwards.
        private static void Halo(Graphics g, PointF centre, float inner, float outer, Color colour)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(centre.X - outer, centre.Y - outer, outer * 2, outer * 2);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterPoint = centre;
                    float edge = 1 - inner / outer;
                    ColorBlend blend = new ColorBlend();
                    blend.Colors = new[] { Color.FromArgb(0, colour), Color.FromArgb(colour.A / 8, colour), Color.FromArgb(colour.A * 2 / 5, colour), colour, colour };
                    blend.Positions = new[] { 0f, edge * 0.35f, edge * 0.7f, edge, 1f };
                    brush.InterpolationColors = blend;
                    g.FillPath(brush, path);
                }
            }
        }

        private static void Glow(Graphics g, PointF centre, float radius, Color colour)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = colour;
                    brush.SurroundColors = new[] { Color.FromArgb(0, colour) };
                    g.FillPath(brush, path);
                }
            }
        }

        // Capitals as outlines with a gradient; y is the line the letters stand on, x the left edge or the middle.
        private static void DrawText(Graphics g, string text, float size, float spacing, float x, float y, bool centred, Color top, Color bottom)
        {
            using (FontFamily family = Serif())
            using (GraphicsPath path = new GraphicsPath())
            using (Font font = new Font(family, size, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                float ascent = size * family.GetCellAscent(FontStyle.Regular) / family.GetEmHeight(FontStyle.Regular), pen = 0;
                foreach (char c in text)
                {
                    path.AddString(c.ToString(), family, (int)FontStyle.Regular, size, new PointF(pen, y - ascent), StringFormat.GenericTypographic);
                    pen += g.MeasureString(c.ToString(), font, PointF.Empty, StringFormat.GenericTypographic).Width + spacing;
                }
                RectangleF bounds = path.GetBounds();
                using (Matrix move = new Matrix(1, 0, 0, 1, x - bounds.X - (centred ? bounds.Width / 2 : 0), 0)) path.Transform(move);
                using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0, bounds.Y - 1, 10, bounds.Height + 2), top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);
            }
        }

        private static FontFamily Serif()
        {
            foreach (string name in new[] { "Palatino Linotype", "Constantia", "Georgia", "Times New Roman" })
            {
                try { return new FontFamily(name); }
                catch (ArgumentException) { } // Not installed: try the next.
            }
            return new FontFamily(GenericFontFamilies.Serif);
        }

        private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
        }
    }
}
