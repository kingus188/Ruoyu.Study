using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AdminTool.Helpers
{
    internal static class FontCache
    {
        private static readonly List<Font> _fonts = new List<Font>();
        private static readonly object _lock = new object();

        public static Font Create(string familyName, float size, FontStyle style = FontStyle.Regular)
        {
            var font = new Font(familyName, size, style);
            lock (_lock)
            {
                _fonts.Add(font);
            }
            return font;
        }

        public static void DisposeAll()
        {
            lock (_lock)
            {
                foreach (var font in _fonts)
                {
                    font.Dispose();
                }
                _fonts.Clear();
            }
        }
    }

    public static class UITheme
    {
        public static readonly Color PrimaryDark = Color.FromArgb(30, 41, 59);
        public static readonly Color Primary = Color.FromArgb(51, 65, 85);
        public static readonly Color Accent = Color.FromArgb(59, 130, 246);
        public static readonly Color AccentHover = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentActive = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentLight = Color.FromArgb(239, 246, 255);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);
        public static readonly Color SuccessLight = Color.FromArgb(240, 253, 244);
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);
        public static readonly Color WarningLight = Color.FromArgb(255, 251, 235);
        public static readonly Color Error = Color.FromArgb(239, 68, 68);
        public static readonly Color ErrorLight = Color.FromArgb(254, 242, 242);
        public static readonly Color Background = Color.FromArgb(248, 250, 252);
        public static readonly Color CardBackground = Color.White;
        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
        public static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color BorderLight = Color.FromArgb(241, 245, 249);
        public static readonly Color InputFocusBorder = Accent;
        public static readonly Color SidebarBg = Color.FromArgb(255, 255, 255);
        public static readonly Color SidebarHover = Color.FromArgb(248, 250, 252);
        public static readonly Color SidebarSelected = Color.FromArgb(239, 246, 255);

        private static Font? _titleFont;
        private static Font? _subTitleFont;
        private static Font? _bodyFont;
        private static Font? _labelFont;
        private static Font? _smallFont;
        private static Font? _monoFont;
        private static readonly object _fontLock = new object();

        private static float GetDpiScale()
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return g.DpiX / 96f;
        }

        public static float DpiScale { get; } = GetDpiScale();

        public static int Scale(int value) => (int)(value * DpiScale);
        public static float Scale(float value) => value * DpiScale;
        public static Size Scale(Size size) => new Size((int)(size.Width * DpiScale), (int)(size.Height * DpiScale));
        public static Padding Scale(Padding padding) => new Padding((int)(padding.Left * DpiScale), (int)(padding.Top * DpiScale), (int)(padding.Right * DpiScale), (int)(padding.Bottom * DpiScale));

        public static Font TitleFont => _titleFont ??= FontCache.Create("Microsoft YaHei", Scale(22), FontStyle.Bold);
        public static Font SubTitleFont => _subTitleFont ??= FontCache.Create("Microsoft YaHei", Scale(15), FontStyle.Bold);
        public static Font BodyFont => _bodyFont ??= FontCache.Create("Microsoft YaHei", Scale(13), FontStyle.Regular);
        public static Font LabelFont => _labelFont ??= FontCache.Create("Microsoft YaHei", Scale(12), FontStyle.Regular);
        public static Font SmallFont => _smallFont ??= FontCache.Create("Microsoft YaHei", Scale(11), FontStyle.Regular);
        public static Font MonoFont => _monoFont ??= FontCache.Create("Consolas", Scale(13), FontStyle.Regular);

        public static void DisposeResources()
        {
            FontCache.DisposeAll();
        }

        public static Button CreatePrimaryButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = Accent,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(BodyFont.FontFamily, 12, FontStyle.Regular),
                Size = new Size(120, 40),
                Cursor = Cursors.Hand,
                Margin = new Padding(4)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.BorderColor = Accent;
            ApplyHoverEffect(btn, Accent, AccentHover, AccentActive);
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
                Font = new Font(BodyFont.FontFamily, 12, FontStyle.Regular),
                Size = new Size(120, 40),
                Cursor = Cursors.Hand,
                Margin = new Padding(4)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Border;
            ApplyHoverEffect(btn, Color.White, Background, Color.FromArgb(241, 245, 249));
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
                Font = new Font(BodyFont.FontFamily, 12, FontStyle.Regular),
                Size = new Size(120, 40),
                Cursor = Cursors.Hand,
                Margin = new Padding(4)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.BorderColor = Error;
            ApplyHoverEffect(btn, Error, Color.FromArgb(220, 38, 38), Color.FromArgb(185, 28, 28));
            return btn;
        }

        public static Button CreateGhostButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = Color.Transparent,
                ForeColor = TextSecondary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(BodyFont.FontFamily, 12, FontStyle.Regular),
                Size = new Size(120, 40),
                Cursor = Cursors.Hand,
                Margin = new Padding(4)
            };
            btn.FlatAppearance.BorderSize = 0;
            ApplyHoverEffect(btn, Color.Transparent, Color.FromArgb(241, 245, 249), Color.FromArgb(226, 232, 240));
            return btn;
        }

        public static TextBox CreateTextBox()
        {
            var txt = new TextBox
            {
                BackColor = Color.White,
                ForeColor = TextPrimary,
                Font = BodyFont,
                Size = new Size(220, 36),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8, 4, 8, 4),
                Margin = new Padding(4)
            };
            ApplyFocusEffect(txt, Border, InputFocusBorder);
            return txt;
        }

        public static Panel CreateCardPanel()
        {
            var panel = new Panel
            {
                BackColor = CardBackground,
                BorderStyle = BorderStyle.None,
                Padding = new Padding(24),
                Margin = new Padding(0, 0, 0, 16),
                Size = new Size(400, 300)
            };
            panel.Paint += (sender, e) =>
            {
                DrawRoundedBorder(e.Graphics, panel.ClientRectangle, Border, 1, 8);
                DrawCardShadow(e.Graphics, panel.ClientRectangle, 8);
            };
            return panel;
        }

        public static Panel CreateModernCard()
        {
            var panel = new Panel
            {
                BackColor = CardBackground,
                BorderStyle = BorderStyle.None,
                Padding = new Padding(24),
                Margin = new Padding(0, 0, 0, 16)
            };
            panel.Paint += (sender, e) =>
            {
                DrawRoundedBorder(e.Graphics, panel.ClientRectangle, Border, 1, 12);
                DrawCardShadow(e.Graphics, panel.ClientRectangle, 12);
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
                Font = FontCache.Create("Microsoft YaHei", 10, FontStyle.Bold),
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(4)
            };
            return lbl;
        }

        public static Panel CreateStatusIndicator(bool isActive)
        {
            var panel = new Panel
            {
                Size = new Size(10, 10),
                BackColor = Color.Transparent,
                BorderStyle = BorderStyle.None
            };
            panel.Paint += (sender, e) =>
            {
                using var brush = new SolidBrush(isActive ? Success : Error);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(brush, 1, 1, panel.Width - 3, panel.Height - 3);
                using var pen = new Pen(isActive ? Color.FromArgb(34, 197, 94) : Color.FromArgb(239, 68, 68), 1);
                e.Graphics.DrawEllipse(pen, 1, 1, panel.Width - 3, panel.Height - 3);
            };
            return panel;
        }

        public static void ApplyHoverEffect(Button btn, Color normal, Color hover, Color active)
        {
            btn.MouseEnter += (sender, e) => btn.BackColor = hover;
            btn.MouseLeave += (sender, e) => btn.BackColor = normal;
            btn.MouseDown += (sender, e) => btn.BackColor = active;
            btn.MouseUp += (sender, e) => btn.BackColor = hover;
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
                txt.BorderStyle = BorderStyle.FixedSingle;
            };
            txt.Leave += (sender, e) =>
            {
                txt.BackColor = Color.White;
                txt.BorderStyle = BorderStyle.FixedSingle;
            };
        }

        public static void DrawRoundedBorder(Graphics g, Rectangle rect, Color color, int thickness, int radius)
        {
            using var path = GetRoundedRect(rect, radius);
            using var pen = new Pen(color, thickness);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawPath(pen, path);
        }

        public static void DrawRoundedRect(Graphics g, Rectangle rect, Color color, int radius)
        {
            using var path = GetRoundedRect(rect, radius);
            using var brush = new SolidBrush(color);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(brush, path);
        }

        public static void DrawCardShadow(Graphics g, Rectangle rect, int radius)
        {
            var shadowRect = new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
            using var path = GetRoundedRect(shadowRect, radius);
            for (int i = 0; i < 3; i++)
            {
                int alpha = 12 - i * 3;
                using var pen = new Pen(Color.FromArgb(alpha, 0, 0, 0), 1);
                var inflateRect = Rectangle.Inflate(shadowRect, i, i);
                using var shadowPath = GetRoundedRect(inflateRect, radius + i);
                g.DrawPath(pen, shadowPath);
            }
        }

        public static GraphicsPath GetRoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int diameter = radius * 2;
            var arc = new Rectangle(rect.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void SetRoundedRegion(Control control, int radius)
        {
            control.Region = new Region(GetRoundedRect(new Rectangle(0, 0, control.Width, control.Height), radius));
            control.SizeChanged += (s, e) =>
            {
                control.Region = new Region(GetRoundedRect(new Rectangle(0, 0, control.Width, control.Height), radius));
            };
        }
    }
}
