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

        /// <summary>The one gold button of a window: Play, or Update.</summary>
        public static void StylePrimaryButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Gold;
            button.ForeColor = OnGold;
            button.Font = new Font(button.Font.FontFamily, button.Font.Size + 2, FontStyle.Bold);
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = GoldLight;
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(160, 128, 50);
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
            // Flat buttons draw disabled text in grey on the gold; dim the gold instead so it stays readable.
            button.EnabledChanged += delegate
            {
                button.BackColor = button.Enabled ? Gold : Color.FromArgb(92, 80, 50);
            };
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
}
