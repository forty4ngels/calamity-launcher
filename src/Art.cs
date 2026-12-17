using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace CalamityLauncher
{
    /// <summary>
    /// The launcher's artwork, all drawn in code: a night sky with a red moon and a falling star,
    /// the "Calamity" wordmark and a 1.0 badge. Nothing here comes from the game.
    /// </summary>
    internal static class Art
    {
        private static readonly string[] SerifFonts = { "Palatino Linotype", "Constantia", "Georgia", "Times New Roman" };

        public static FontFamily Serif()
        {
            foreach (string name in SerifFonts)
            {
                try
                {
                    FontFamily family = new FontFamily(name);
                    if (family.IsStyleAvailable(FontStyle.Regular)) return family;
                }
                catch (ArgumentException)
                {
                    // Not installed: try the next.
                }
            }
            return FontFamily.GenericSerif;
        }

        /// <summary>Sky, stars, moon and falling star, filling the rectangle.</summary>
        public static void DrawSky(Graphics g, Rectangle area, bool withMeteor)
        {
            float bannerScale = area.Height / 150f;
            DrawSky(g, area, new PointF(area.Right - 92 * bannerScale, area.Top + 66 * bannerScale), 40 * bannerScale, withMeteor);
        }

        /// <summary>Sky, stars, moon (at the given place and size) and falling star, filling the rectangle.</summary>
        public static void DrawSky(Graphics g, Rectangle area, PointF centre, float radius, bool withMeteor)
        {
            float scale = radius / 40f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush sky = new LinearGradientBrush(area, Color.FromArgb(10, 13, 24), Color.FromArgb(24, 30, 50), LinearGradientMode.Vertical))
            {
                g.FillRectangle(sky, area);
            }

            // The same stars every time.
            Random random = new Random(1010);
            int count = Math.Max(60, (int)(area.Width * (long)area.Height / (870 * scale * scale)));
            for (int i = 0; i < count; i++)
            {
                float x = area.Left + (float)random.NextDouble() * area.Width;
                float y = area.Top + (float)random.NextDouble() * area.Height;
                float size = (0.6f + (float)random.NextDouble() * (i % 9 == 0 ? 1.8f : 0.9f)) * scale;
                int alpha = 70 + random.Next(170);
                using (SolidBrush star = new SolidBrush(Color.FromArgb(alpha, 230, 226, 214)))
                {
                    g.FillEllipse(star, x, y, size, size);
                }
            }

            DrawMoon(g, centre, radius);

            if (withMeteor)
            {
                // A falling star crossing towards the lower left, brightest at its head.
                PointF head = new PointF(centre.X - 132 * scale, centre.Y + 24 * scale);
                PointF tail = new PointF(head.X + 112 * scale, head.Y - 48 * scale);
                using (LinearGradientBrush trail = new LinearGradientBrush(tail, head, Color.FromArgb(0, 255, 170, 90), Color.FromArgb(220, 255, 200, 140)))
                using (Pen pen = new Pen(trail, 2.2f * scale))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, tail, head);
                }
                FillGlow(g, head, 7 * scale, Color.FromArgb(200, 255, 210, 150));
                using (SolidBrush core = new SolidBrush(Color.FromArgb(255, 255, 240, 210)))
                {
                    g.FillEllipse(core, head.X - 1.6f * scale, head.Y - 1.6f * scale, 3.2f * scale, 3.2f * scale);
                }
            }
        }

        public static void DrawMoon(Graphics g, PointF centre, float radius)
        {
            FillGlow(g, centre, radius * 1.75f, Color.FromArgb(90, 200, 60, 30));

            RectangleF disc = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(disc);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterPoint = new PointF(centre.X - radius * 0.35f, centre.Y - radius * 0.35f);
                    brush.CenterColor = Color.FromArgb(232, 104, 60);
                    brush.SurroundColors = new[] { Color.FromArgb(110, 26, 18) };
                    g.FillPath(brush, path);
                }

                // Craters, clipped to the disc.
                Region old = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                float[,] craters = { { -0.30f, -0.18f, 0.22f }, { 0.28f, 0.30f, 0.15f }, { 0.10f, -0.45f, 0.10f }, { -0.05f, 0.42f, 0.09f }, { 0.48f, -0.12f, 0.08f } };
                using (SolidBrush crater = new SolidBrush(Color.FromArgb(60, 70, 12, 8)))
                {
                    for (int i = 0; i < craters.GetLength(0); i++)
                    {
                        float r = craters[i, 2] * radius;
                        g.FillEllipse(crater, centre.X + craters[i, 0] * radius - r, centre.Y + craters[i, 1] * radius - r, r * 2, r * 2);
                    }
                }
                // Shade the lower right edge.
                using (GraphicsPath shadowPath = new GraphicsPath())
                {
                    shadowPath.AddEllipse(centre.X - radius * 0.6f, centre.Y - radius * 0.6f, radius * 2.4f, radius * 2.4f);
                    using (PathGradientBrush shadow = new PathGradientBrush(shadowPath))
                    {
                        shadow.CenterColor = Color.FromArgb(150, 20, 6, 6);
                        shadow.SurroundColors = new[] { Color.FromArgb(0, 20, 6, 6) };
                        shadow.CenterPoint = new PointF(centre.X + radius * 1.1f, centre.Y + radius * 1.1f);
                        g.FillPath(shadow, shadowPath);
                    }
                }
                g.Clip = old;
            }
        }

        private static void FillGlow(Graphics g, PointF centre, float radius, Color colour)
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

        /// <summary>Draws text letter by letter with extra spacing, filled with a vertical gold gradient. Returns the width used.</summary>
        public static float DrawSpacedText(Graphics g, string text, FontFamily family, float emSize, PointF origin, float spacing, Color top, Color bottom)
        {
            float width;
            using (GraphicsPath path = SpacedTextPath(g, text, family, FontStyle.Regular, emSize, origin, spacing, out width))
            {
                RectangleF bounds = path.GetBounds();
                if (bounds.Height > 0)
                {
                    using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(bounds.X, bounds.Y - 1, bounds.Width + 1, bounds.Height + 2), top, bottom, LinearGradientMode.Vertical))
                    {
                        g.FillPath(brush, path);
                    }
                }
                return width;
            }
        }

        /// <summary>The outline of text laid out letter by letter with extra spacing; width is the advance used.</summary>
        public static GraphicsPath SpacedTextPath(Graphics g, string text, FontFamily family, FontStyle style, float emSize, PointF origin, float spacing, out float width)
        {
            GraphicsPath path = new GraphicsPath();
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (Font font = new Font(family, emSize, style, GraphicsUnit.Pixel))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float x = origin.X;
                foreach (char c in text)
                {
                    string letter = c.ToString();
                    path.AddString(letter, family, (int)style, emSize, new PointF(x, origin.Y), format);
                    x += g.MeasureString(letter, font, PointF.Empty, format).Width + spacing;
                }
                width = text.Length == 0 ? 0 : x - spacing - origin.X;
            }
            return path;
        }

        /// <summary>
        /// The image shown in place of the wordmark, if the user put one next to the launcher or in its
        /// settings folder (banner.png). This lets anyone use artwork of their own without it being part
        /// of the launcher.
        /// </summary>
        public static Image LoadCustomBanner()
        {
            string[] places =
            {
                Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "banner.png"),
                Path.Combine(Path.GetDirectoryName(Settings.FilePath), "banner.png")
            };
            foreach (string place in places)
            {
                try
                {
                    if (!File.Exists(place)) continue;
                    // Copy into memory so the file is not kept locked.
                    using (MemoryStream stream = new MemoryStream(File.ReadAllBytes(place)))
                    using (Image image = Image.FromStream(stream))
                    {
                        return new Bitmap(image);
                    }
                }
                catch (Exception)
                {
                    // Not a readable image: fall back to the drawn wordmark.
                }
            }
            return null;
        }

        /// <summary>The application icon at one size: the red moon on a dark rounded square with a gold rim.</summary>
        public static Bitmap DrawIcon(int size)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float inset = size * 0.04f;
                RectangleF square = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);
                using (GraphicsPath rounded = RoundedRectangle(square, size * 0.2f))
                {
                    using (LinearGradientBrush back = new LinearGradientBrush(square, Color.FromArgb(14, 18, 32), Color.FromArgb(30, 38, 62), LinearGradientMode.Vertical))
                    {
                        g.FillPath(back, rounded);
                    }
                    Region old = g.Clip;
                    g.SetClip(rounded, CombineMode.Intersect);
                    DrawMoon(g, new PointF(size * 0.5f, size * 0.5f), size * 0.3f);
                    g.Clip = old;
                    using (Pen rim = new Pen(Theme.Gold, Math.Max(1f, size / 20f)))
                    {
                        g.DrawPath(rim, rounded);
                    }
                }
            }
            return bitmap;
        }

        public static GraphicsPath RoundedRectangle(RectangleF r, float radius)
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

        /// <summary>
        /// Writes everything the build needs into a folder: calamity.ico, and the installer's wizard
        /// images (wizard-NNN.bmp for the side panel, wizard-small-NNN.bmp for the header) at 100%
        /// and 200% size. Used by build.bat, so no image file is kept in the repository.
        /// </summary>
        public static void WriteBuildArt(string folder)
        {
            Directory.CreateDirectory(folder);
            WriteIcon(Path.Combine(folder, "calamity.ico"));
            foreach (int percent in new[] { 100, 200 })
            {
                float k = percent / 100f;
                using (Bitmap side = DrawWizardSide((int)(164 * k), (int)(314 * k)))
                    side.Save(Path.Combine(folder, "wizard-" + percent + ".bmp"), ImageFormat.Bmp);
                using (Bitmap small = DrawWizardSmall((int)(55 * k)))
                    small.Save(Path.Combine(folder, "wizard-small-" + percent + ".bmp"), ImageFormat.Bmp);
            }
        }

        /// <summary>The tall picture on the installer's first and last pages: sky, moon and the wordmark.</summary>
        public static Bitmap DrawWizardSide(int width, int height)
        {
            Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            float k = width / 164f;
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Rectangle area = new Rectangle(0, 0, width, height);
                DrawSky(g, area, new PointF(width * 0.5f, height * 0.3f), 44 * k, false);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                FontFamily serif = Serif();
                Color light = Color.FromArgb(246, 234, 200);
                Color deep = Color.FromArgb(196, 160, 82);

                DrawCentred(g, "CALAMITY", serif, 21 * k, 2.5f * k, width, height * 0.62f + 2 * k, light, deep);
                DrawCentred(g, "LAUNCHER", serif, 10 * k, 5 * k, width, height * 0.62f + 32 * k, Theme.GoldLight, Theme.Gold);

                RectangleF badge = new RectangleF((width - 38 * k) / 2f, height * 0.62f + 56 * k, 38 * k, 22 * k);
                using (GraphicsPath frame = RoundedRectangle(badge, 3 * k))
                using (Pen pen = new Pen(Theme.Gold, 1.2f * k))
                {
                    g.DrawPath(pen, frame);
                }
                using (Font badgeFont = new Font(serif, 13 * k, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush text = new SolidBrush(light))
                using (StringFormat centred = new StringFormat())
                {
                    centred.Alignment = StringAlignment.Center;
                    centred.LineAlignment = StringAlignment.Center;
                    g.DrawString("1.0", badgeFont, text, badge, centred);
                }
            }
            return bitmap;
        }

        private static void DrawCentred(Graphics g, string text, FontFamily family, float emSize, float spacing, int width, float y, Color top, Color bottom)
        {
            float advance;
            using (GraphicsPath probe = SpacedTextPath(g, text, family, FontStyle.Regular, emSize, PointF.Empty, spacing, out advance))
            {
                RectangleF bounds = probe.GetBounds();
                DrawSpacedText(g, text, family, emSize, new PointF((width - bounds.Width) / 2f - bounds.X, y), spacing, top, bottom);
            }
        }

        /// <summary>The small picture in the corner of the installer's inner pages: the icon on white.</summary>
        public static Bitmap DrawWizardSmall(int size)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (Bitmap icon = DrawIcon(size))
            {
                g.Clear(Color.White);
                g.DrawImage(icon, 0, 0, size, size);
            }
            return bitmap;
        }

        /// <summary>
        /// Writes the README banner (docs/banner.png, 1280 x 320): the icon, the wordmark with the 1.0
        /// badge, and the sky with the moon and falling star. Run "CalamityLauncher.exe --makebanner
        /// docs\banner.png" again whenever the colours, icon or wordmark change.
        /// </summary>
        public static void WriteReadmeBanner(string path)
        {
            const int W = 1280, H = 320;
            using (Bitmap bitmap = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(Color.Transparent);
                    RectangleF frame = new RectangleF(1, 1, W - 2, H - 2);
                    using (GraphicsPath rounded = RoundedRectangle(frame, 22))
                    {
                        g.SetClip(rounded);
                        DrawSky(g, new Rectangle(0, 0, W, H), new PointF(W - 150, 128), 76, true);

                        // The icon at the left, on a soft gold glow.
                        FillGlow(g, new PointF(150, 160), 150, Color.FromArgb(55, Theme.GoldLight));
                        using (Bitmap icon = DrawIcon(184))
                            g.DrawImage(icon, 58, 68, 184, 184);

                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        FontFamily serif = Serif();
                        Color light = Color.FromArgb(246, 234, 200);
                        Color deep = Color.FromArgb(196, 160, 82);
                        float left = 286;
                        float width = DrawSpacedText(g, "CALAMITY", serif, 78, new PointF(left, 62), 10, light, deep);
                        DrawSpacedText(g, "LAUNCHER", serif, 25, new PointF(left + 4, 156), 17, Theme.GoldLight, Theme.Gold);

                        RectangleF badge = new RectangleF(left + width + 24, 96, 78, 44);
                        using (GraphicsPath box = RoundedRectangle(badge, 7))
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(120, 10, 12, 20)))
                        using (Pen pen = new Pen(Theme.Gold, 2.2f))
                        {
                            g.FillPath(fill, box);
                            g.DrawPath(pen, box);
                        }
                        using (Font badgeFont = new Font(serif, 28, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (SolidBrush text = new SolidBrush(light))
                        using (StringFormat centred = new StringFormat())
                        {
                            centred.Alignment = StringAlignment.Center;
                            centred.LineAlignment = StringAlignment.Center;
                            g.DrawString("1.0", badgeFont, text, badge, centred);
                        }

                        // A gold rule that fades out at both ends, as in the window's banner.
                        RectangleF rule = new RectangleF(left, 208, W - left - 120, 2);
                        using (LinearGradientBrush brush = new LinearGradientBrush(rule, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
                        {
                            ColorBlend blend = new ColorBlend();
                            blend.Colors = new[] { Color.FromArgb(0, Theme.Gold), Theme.Gold, Theme.Gold, Color.FromArgb(0, Theme.Gold) };
                            blend.Positions = new[] { 0f, 0.06f, 0.55f, 1f };
                            brush.InterpolationColors = blend;
                            g.FillRectangle(brush, rule);
                        }
                        using (Font small = new Font("Segoe UI", 21, FontStyle.Regular, GraphicsUnit.Pixel))
                        using (SolidBrush muted = new SolidBrush(Theme.Caption))
                            g.DrawString("for FINAL FANTASY XIV 1.23b private servers", small, muted, left, 222);

                        g.ResetClip();
                        using (Pen rim = new Pen(Color.FromArgb(150, Theme.Gold), 2f))
                            g.DrawPath(rim, rounded);
                    }
                }
                string folder = Path.GetDirectoryName(Path.GetFullPath(path));
                Directory.CreateDirectory(folder);
                bitmap.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>Writes the application icon as a .ico file (PNG images at 16 to 256 pixels).</summary>
        public static void WriteIcon(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int size in sizes)
            {
                using (Bitmap bitmap = DrawIcon(size))
                using (MemoryStream png = new MemoryStream())
                {
                    bitmap.Save(png, ImageFormat.Png);
                    images.Add(png.ToArray());
                }
            }
            using (BinaryWriter writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(images[i].Length);
                    writer.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) writer.Write(image);
            }
        }
    }

    /// <summary>The banner across the top of the main window.</summary>
    internal sealed class Banner : Control
    {
        private readonly Image custom = Art.LoadCustomBanner();
        private readonly FontFamily serif = Art.Serif();

        public Banner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public bool HasCustomImage { get { return custom != null; } }

        protected override void Dispose(bool disposing)
        {
            if (disposing && custom != null) custom.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle area = ClientRectangle;
            Art.DrawSky(g, area, custom == null);
            float scale = area.Height / 150f;

            if (custom != null)
            {
                // Fit the user's image inside the banner, keeping its proportions.
                float margin = 10 * scale;
                float fit = Math.Min((area.Width - 2 * margin) / custom.Width, (area.Height - 2 * margin) / custom.Height);
                float w = custom.Width * fit, h = custom.Height * fit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(custom, area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
                return;
            }

            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Color light = Color.FromArgb(246, 234, 200);
            Color deep = Color.FromArgb(196, 160, 82);
            float left = 28 * scale;
            float width = Art.DrawSpacedText(g, "CALAMITY", serif, 44 * scale, new PointF(left, 26 * scale), 6 * scale, light, deep);
            Art.DrawSpacedText(g, "LAUNCHER", serif, 14 * scale, new PointF(left + 2 * scale, 80 * scale), 9.5f * scale, Theme.GoldLight, Theme.Gold);

            // The 1.0 badge, beside the wordmark.
            RectangleF badge = new RectangleF(left + width + 14 * scale, 36 * scale, 46 * scale, 26 * scale);
            using (GraphicsPath frame = Art.RoundedRectangle(badge, 4 * scale))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(120, 10, 12, 20)))
            using (Pen pen = new Pen(Theme.Gold, 1.2f * scale))
            {
                g.FillPath(fill, frame);
                g.DrawPath(pen, frame);
            }
            using (Font badgeFont = new Font(serif, 16 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush text = new SolidBrush(light))
            using (StringFormat centred = new StringFormat())
            {
                centred.Alignment = StringAlignment.Center;
                centred.LineAlignment = StringAlignment.Center;
                g.DrawString("1.0", badgeFont, text, badge, centred);
            }

            // A gold rule that fades out at both ends.
            float ruleY = 108 * scale;
            RectangleF rule = new RectangleF(left, ruleY, area.Width - 2 * left, 1.2f * scale);
            using (LinearGradientBrush brush = new LinearGradientBrush(rule, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] { Color.FromArgb(0, Theme.Gold), Theme.Gold, Theme.Gold, Color.FromArgb(0, Theme.Gold) };
                blend.Positions = new[] { 0f, 0.08f, 0.6f, 1f };
                brush.InterpolationColors = blend;
                g.FillRectangle(brush, rule);
            }

            using (Font small = new Font(Font.FontFamily, 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush muted = new SolidBrush(Theme.Caption))
            {
                g.DrawString("for FINAL FANTASY XIV 1.23b", small, muted, left, 117 * scale);
            }
        }
    }
}
