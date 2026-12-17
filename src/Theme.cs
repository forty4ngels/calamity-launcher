using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CalamityLauncher
{
    /// <summary>The launcher's dark look: colours and helpers that style the stock controls.</summary>
    internal static class Theme
    {
        public static readonly Color Window = Color.FromArgb(18, 20, 28);
        public static readonly Color Footer = Color.FromArgb(13, 15, 21);
        public static readonly Color FieldBack = Color.FromArgb(27, 31, 43);
        public static readonly Color FieldBorder = Color.FromArgb(52, 58, 76);
        public static readonly Color Divider = Color.FromArgb(38, 42, 56);
        public static readonly Color Text = Color.FromArgb(216, 212, 200);
        public static readonly Color Caption = Color.FromArgb(154, 150, 140);
        public static readonly Color Muted = Color.FromArgb(128, 126, 120);
        public static readonly Color Gold = Color.FromArgb(184, 150, 62);
        public static readonly Color GoldLight = Color.FromArgb(214, 180, 92);
        public static readonly Color GoldText = Color.FromArgb(201, 168, 90);
        public static readonly Color OnGold = Color.FromArgb(26, 20, 8);
        public static readonly Color Good = Color.FromArgb(127, 174, 122);
        public static readonly Color Bad = Color.FromArgb(224, 112, 90);
        public static readonly Color ButtonBack = Color.FromArgb(32, 36, 50);
        public static readonly Color ButtonHover = Color.FromArgb(44, 50, 68);

        public static void ApplyToForm(Form form)
        {
            form.BackColor = Window;
            form.ForeColor = Text;
            form.HandleCreated += delegate { UseDarkTitleBar(form.Handle); };
        }

        public static void StyleButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = ButtonBack;
            button.ForeColor = Text;
            button.FlatAppearance.BorderColor = FieldBorder;
            button.FlatAppearance.MouseOverBackColor = ButtonHover;
            button.FlatAppearance.MouseDownBackColor = FieldBack;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
        }

        public static void StyleLink(LinkLabel link)
        {
            link.LinkColor = GoldText;
            link.ActiveLinkColor = GoldLight;
            link.VisitedLinkColor = GoldText;
            link.LinkBehavior = LinkBehavior.HoverUnderline;
        }

        public static void StyleCheckBox(CheckBox box)
        {
            box.FlatStyle = FlatStyle.Flat;
            box.ForeColor = Text;
            box.FlatAppearance.BorderColor = FieldBorder;
            box.FlatAppearance.CheckedBackColor = FieldBack;
            box.Cursor = Cursors.Hand;
        }

        public static void StyleNumber(NumericUpDown box)
        {
            box.BackColor = FieldBack;
            box.ForeColor = Text;
            box.BorderStyle = BorderStyle.FixedSingle;
        }

        public static Label MakeCaption(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.ForeColor = Caption;
            return label;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Asks Windows 10 (2004 and later) and 11 for a dark title bar. Older Windows ignores it.</summary>
        private static void UseDarkTitleBar(IntPtr handle)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref on, sizeof(int)); // Windows 10 before 2004
            }
            catch (Exception)
            {
                // dwmapi missing or refusing: keep the normal title bar.
            }
        }
    }

    /// <summary>
    /// A text box on the dark theme: a borderless TextBox inside a panel that draws a thin border,
    /// gold while the box has the focus.
    /// </summary>
    internal sealed class Field : Panel
    {
        public readonly TextBox Box;

        public Field(TextBox box)
        {
            Box = box;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Theme.FieldBack;
            box.ForeColor = Theme.Text;
            box.Dock = DockStyle.Fill;
            BackColor = Theme.FieldBack;
            Padding = new Padding(7, 5, 7, 4);
            Controls.Add(box);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            box.EnabledChanged += delegate { BackColor = box.BackColor = box.Enabled ? Theme.FieldBack : Theme.Window; Invalidate(); };
            // Clicking the padding should still put the caret in the box.
            Click += delegate { box.Focus(); };
            Cursor = Cursors.IBeam;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            return new Size(base.GetPreferredSize(proposedSize).Width, Box.PreferredHeight + Padding.Vertical);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            Height = Box.PreferredHeight + Padding.Vertical;
            base.OnLayout(levent);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Box.Focused ? Theme.Gold : Theme.FieldBorder))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    /// <summary>A progress bar in the theme's colours (the system one ignores them).</summary>
    internal sealed class ThemedProgressBar : Control
    {
        private int value;
        public int Maximum = 1000;

        public ThemedProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Height = 10;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int clamped = Math.Max(0, Math.Min(Maximum, value));
                if (clamped == this.value) return;
                this.value = clamped;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.FieldBack);
            int filled = Maximum <= 0 ? 0 : (int)((long)(Width - 2) * value / Maximum);
            if (filled > 0)
            {
                Rectangle bar = new Rectangle(1, 1, filled, Height - 2);
                using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Theme.Gold, Theme.GoldLight, LinearGradientMode.Horizontal))
                {
                    g.FillRectangle(brush, bar);
                }
            }
            using (Pen pen = new Pen(Theme.FieldBorder))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    /// <summary>
    /// The one gold button of a window (Play, or Update): rounded, with a gold gradient, a soft
    /// highlight along the top, serif lettering and an optional play triangle.
    /// </summary>
    internal sealed class GoldButton : Button
    {
        private bool hover, pressed;
        private readonly FontFamily serif = Art.Serif();

        /// <summary>Draw a play triangle before the text.</summary>
        public bool ShowPlayIcon;

        /// <summary>Extra space between letters, as a share of the letter size.</summary>
        public float LetterSpacing = 0.05f;

        public GoldButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { hover = pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color top, bottom, border, text;
            if (!Enabled)
            {
                top = Color.FromArgb(98, 86, 58); bottom = Color.FromArgb(70, 60, 40);
                border = Color.FromArgb(58, 50, 34); text = Color.FromArgb(44, 38, 24);
            }
            else if (pressed)
            {
                top = Color.FromArgb(150, 116, 44); bottom = Color.FromArgb(196, 160, 74);
                border = Color.FromArgb(96, 72, 24); text = Theme.OnGold;
            }
            else if (hover)
            {
                top = Color.FromArgb(246, 218, 140); bottom = Color.FromArgb(190, 150, 62);
                border = Color.FromArgb(120, 92, 32); text = Theme.OnGold;
            }
            else
            {
                top = Color.FromArgb(232, 200, 116); bottom = Color.FromArgb(166, 128, 48);
                border = Color.FromArgb(110, 82, 28); text = Theme.OnGold;
            }

            float radius = Math.Max(3f, Height * 0.14f);
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath shape = Art.RoundedRectangle(outer, radius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(outer, top, bottom, LinearGradientMode.Vertical))
                {
                    g.FillPath(fill, shape);
                }

                // A soft light band across the upper half.
                if (Enabled && !pressed)
                {
                    RectangleF band = new RectangleF(outer.X + 1.5f, outer.Y + 1.5f, outer.Width - 3, outer.Height * 0.48f);
                    using (GraphicsPath bandPath = Art.RoundedRectangle(band, Math.Max(2f, radius - 1.5f)))
                    using (LinearGradientBrush shine = new LinearGradientBrush(new RectangleF(band.X, band.Y - 1, band.Width, band.Height + 2), Color.FromArgb(hover ? 90 : 70, 255, 250, 225), Color.FromArgb(0, 255, 250, 225), LinearGradientMode.Vertical))
                    {
                        g.FillPath(shine, bandPath);
                    }
                }

                // A thin lighter line just inside the edge, brightest at the top.
                RectangleF inner = new RectangleF(outer.X + 1, outer.Y + 1, outer.Width - 2, outer.Height - 2);
                using (GraphicsPath innerPath = Art.RoundedRectangle(inner, Math.Max(2f, radius - 1)))
                using (LinearGradientBrush rimBrush = new LinearGradientBrush(new RectangleF(inner.X, inner.Y - 1, inner.Width, inner.Height + 2), Color.FromArgb(Enabled ? 150 : 40, 255, 240, 196), Color.FromArgb(0, 255, 240, 196), LinearGradientMode.Vertical))
                using (Pen rim = new Pen(rimBrush, 1f))
                {
                    g.DrawPath(rim, innerPath);
                }

                using (Pen edge = new Pen(border, 1f))
                {
                    g.DrawPath(edge, shape);
                }
            }

            // Keyboard focus: a dark dotted line inside the edge.
            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF focus = new RectangleF(outer.X + 4, outer.Y + 4, outer.Width - 8, outer.Height - 8);
                using (GraphicsPath focusPath = Art.RoundedRectangle(focus, Math.Max(2f, radius - 3)))
                using (Pen dotted = new Pen(Color.FromArgb(120, Theme.OnGold), 1f))
                {
                    dotted.DashStyle = DashStyle.Dot;
                    g.DrawPath(dotted, focusPath);
                }
            }

            // Lettering, centred, with the play triangle in front of it if wanted.
            float emSize = Font.SizeInPoints * g.DpiY / 72f * 1.15f;
            float width;
            using (GraphicsPath letters = Art.SpacedTextPath(g, Text, serif, FontStyle.Bold, emSize, PointF.Empty, emSize * LetterSpacing, out width))
            {
                RectangleF bounds = letters.GetBounds();
                if (bounds.Width <= 0) return;
                float icon = ShowPlayIcon ? bounds.Height * 0.95f : 0;
                float gap = ShowPlayIcon ? bounds.Height * 0.6f : 0;
                float total = icon + gap + bounds.Width;
                float offset = pressed ? 1 : 0;
                float left = (Width - total) / 2f;
                float topY = (Height - bounds.Height) / 2f + offset;

                using (Matrix move = new Matrix())
                {
                    move.Translate(left + icon + gap - bounds.X, topY - bounds.Y);
                    letters.Transform(move);
                }

                using (GraphicsPath triangle = new GraphicsPath())
                {
                    if (ShowPlayIcon)
                    {
                        float h = bounds.Height;
                        triangle.AddPolygon(new[]
                        {
                            new PointF(left, topY),
                            new PointF(left + icon, topY + h / 2f),
                            new PointF(left, topY + h)
                        });
                    }

                    // A light engraved edge below the dark lettering.
                    if (Enabled)
                    {
                        using (Matrix down = new Matrix())
                        using (GraphicsPath glow = (GraphicsPath)letters.Clone())
                        using (GraphicsPath glowTriangle = (GraphicsPath)triangle.Clone())
                        using (SolidBrush light = new SolidBrush(Color.FromArgb(pressed ? 40 : 90, 255, 244, 210)))
                        {
                            down.Translate(0, 1);
                            glow.Transform(down);
                            glowTriangle.Transform(down);
                            g.FillPath(light, glow);
                            if (ShowPlayIcon) g.FillPath(light, glowTriangle);
                        }
                    }
                    using (SolidBrush ink = new SolidBrush(text))
                    {
                        g.FillPath(ink, letters);
                        if (ShowPlayIcon) g.FillPath(ink, triangle);
                    }
                }
            }
        }
    }
}
