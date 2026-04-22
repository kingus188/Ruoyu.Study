using System;
using System.Drawing;
using System.Windows.Forms;

namespace AdminTool.Helpers
{
    public static class UITheme
    {
        public static readonly Color PrimaryDark = Color.FromArgb(45, 55, 72);
        public static readonly Color Primary = Color.FromArgb(74, 85, 104);
        public static readonly Color Accent = Color.FromArgb(49, 130, 206);
        public static readonly Color AccentHover = Color.FromArgb(66, 153, 225);
        public static readonly Color AccentActive = Color.FromArgb(43, 108, 176);
        public static readonly Color Success = Color.FromArgb(56, 161, 105);
        public static readonly Color Warning = Color.FromArgb(214, 158, 46);
        public static readonly Color Error = Color.FromArgb(229, 62, 62);
        public static readonly Color Background = Color.FromArgb(247, 250, 252);
        public static readonly Color CardBackground = Color.White;
        public static readonly Color TextPrimary = Color.FromArgb(26, 32, 44);
        public static readonly Color TextSecondary = Color.FromArgb(113, 128, 150);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color InputFocusBorder = Accent;

        public static readonly Font TitleFont = new Font("Microsoft YaHei", 16, FontStyle.Bold);
        public static readonly Font SubTitleFont = new Font("Microsoft YaHei", 14, FontStyle.Bold);
        public static readonly Font BodyFont = new Font("Microsoft YaHei", 12, FontStyle.Regular);
        public static readonly Font LabelFont = new Font("Microsoft YaHei", 11, FontStyle.Regular);
        public static readonly Font SmallFont = new Font("Microsoft YaHei", 10, FontStyle.Regular);
        public static readonly Font MonoFont = new Font("Consolas", 12, FontStyle.Regular);

        public static Button CreatePrimaryButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = Accent,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = BodyFont,
                Size = new Size(100, 36),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.BorderColor = Accent;
            ApplyHoverEffect(btn, Accent, AccentHover);
            return btn;
        }

        public static Button CreateSecondaryButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = Color.White,
                ForeColor = Primary,
                FlatStyle = FlatStyle.Flat,
                Font = BodyFont,
                Size = new Size(100, 36),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Border;
            ApplyHoverEffect(btn, Color.White, Background);
            return btn;
        }

        public static Button CreateDangerButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = Error,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = BodyFont,
                Size = new Size(100, 36),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.BorderColor = Error;
            ApplyHoverEffect(btn, Error, Color.FromArgb(245, 101, 101));
            return btn;
        }

        public static TextBox CreateTextBox()
        {
            var txt = new TextBox
            {
                BackColor = Color.White,
                ForeColor = TextPrimary,
                Font = BodyFont,
                Size = new Size(220, 32),
                BorderStyle = BorderStyle.FixedSingle
            };
            ApplyFocusEffect(txt, Border, InputFocusBorder);
            return txt;
        }

        public static Panel CreateCardPanel()
        {
            var panel = new Panel
            {
                BackColor = CardBackground,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(16),
                Size = new Size(400, 300)
            };
            panel.Paint += (sender, e) =>
            {
                using (var pen = new Pen(Border, 1))
                {
                    var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
                    e.Graphics.DrawRectangle(pen, rect);
                }
            };
            return panel;
        }

        public static Label CreateBadge(string text, Color backColor, Color foreColor)
        {
            var lbl = new Label
            {
                Text = text,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Font("Microsoft YaHei", 9, FontStyle.Bold),
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(6, 2, 6, 2),
                Margin = new Padding(4)
            };
            return lbl;
        }

        public static Panel CreateStatusIndicator(bool isActive)
        {
            var panel = new Panel
            {
                Size = new Size(12, 12),
                BackColor = isActive ? Success : Error,
                BorderStyle = BorderStyle.None
            };
            panel.Paint += (sender, e) =>
            {
                using (var brush = new SolidBrush(panel.BackColor))
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    e.Graphics.FillEllipse(brush, 0, 0, panel.Width - 1, panel.Height - 1);
                }
            };
            return panel;
        }

        public static void ApplyHoverEffect(Button btn, Color normal, Color hover)
        {
            btn.MouseEnter += (sender, e) => btn.BackColor = hover;
            btn.MouseLeave += (sender, e) => btn.BackColor = normal;
        }

        public static void ApplyFocusEffect(TextBox txt, Color normalBorder, Color focusBorder)
        {
            txt.Enter += (sender, e) =>
            {
                txt.BackColor = Color.White;
            };
            txt.Leave += (sender, e) =>
            {
                txt.BackColor = Color.White;
            };
        }
    }
}
