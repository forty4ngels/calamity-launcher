using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Zodiark;

namespace ZodiarkLauncher
{
    /// <summary>
    /// Where the launcher uses the Zodiark art (ZodiarkArt.cs, shared with the Zodiark Manager), and the
    /// lettering of its buttons. Everything is drawn in code; nothing comes from the game.
    /// </summary>
    internal static class Art
    {
        public const string Part = "Launcher";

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
        /// Writes everything the build needs into a folder: zodiark.ico, and the installer's wizard
        /// images (wizard-NNN.bmp for the side panel, wizard-small-NNN.bmp for the header) at 100%
        /// and 200% size. Used by build.bat, so none of these files is kept in the repository.
        /// </summary>
        public static void WriteBuildArt(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "zodiark.ico"), ZodiarkArt.IconBytes(false));
            foreach (int percent in new[] { 100, 200 })
            {
                using (Bitmap side = ZodiarkArt.DrawWizardSide(164 * percent / 100, 314 * percent / 100, Part))
                    side.Save(Path.Combine(folder, "wizard-" + percent + ".bmp"), ImageFormat.Bmp);
                using (Bitmap small = ZodiarkArt.DrawWizardSmall(55 * percent / 100, false))
                    small.Save(Path.Combine(folder, "wizard-small-" + percent + ".bmp"), ImageFormat.Bmp);
            }
        }

        /// <summary>
        /// Writes the README's two banners into a folder: banner-light.png for GitHub's light pages and
        /// banner-dark.png for its dark ones. Run "ZodiarkLauncher.exe --makebanner docs" again whenever
        /// the art changes.
        /// </summary>
        public static void WriteReadmeBanners(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (bool dark in new[] { false, true })
                using (Bitmap banner = ZodiarkArt.DrawBanner(Part, dark))
                    banner.Save(Path.Combine(folder, dark ? "banner-dark.png" : "banner-light.png"), ImageFormat.Png);
        }
    }

    /// <summary>The banner across the top of the main window.</summary>
    internal sealed class Banner : Control
    {
        private readonly Image custom = Art.LoadCustomBanner();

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

            if (custom != null)
            {
                // Fit the user's image inside the banner, keeping its proportions.
                ZodiarkArt.DrawHeadGround(g, area, false);
                float margin = 10 * area.Height / 150f;
                float fit = Math.Min((area.Width - 2 * margin) / custom.Width, (area.Height - 2 * margin) / custom.Height);
                float w = custom.Width * fit, h = custom.Height * fit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(custom, area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
                return;
            }

            ZodiarkArt.DrawHead(g, area, Art.Part);
        }
    }
}
