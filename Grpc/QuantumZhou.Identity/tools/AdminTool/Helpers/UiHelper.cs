using System;
using System.Drawing;
using System.Windows.Forms;
using AdminTool.Helpers;

namespace AdminTool.Helpers
{
    public static class UiHelper
    {
        public static void ShowSuccess(string message, string title = "成功")
        {
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void ShowWarning(string message, string title = "提示")
        {
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static void ShowError(string message, string title = "错误")
        {
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static void ShowConfirmation(string message, string title, Action onYes, string? caption = "确认")
        {
            if (MessageBox.Show(message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                onYes();
            }
        }

        public static void SetStatusLabel(Label label, string message, Color color)
        {
            label.Text = message;
            label.ForeColor = color;
        }

        public static void UpdateButtonState(Button button, string normalText, bool enabled)
        {
            button.Enabled = enabled;
            button.Text = normalText;
        }

        public static Panel CreateIconPanel(string iconText, Color bgColor, Color foreColor, int size = 40)
        {
            var panel = new Panel
            {
                Size = new Size(size, size),
                BackColor = bgColor,
                BorderStyle = BorderStyle.None
            };
            UITheme.SetRoundedRegion(panel, size / 2);

            var lbl = new Label
            {
                Text = iconText,
                Font = new Font("Segoe UI Emoji", size / 2 + 2, FontStyle.Regular),
                ForeColor = foreColor,
                AutoSize = false,
                Size = new Size(size, size),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 0)
            };
            panel.Controls.Add(lbl);
            return panel;
        }

        public static Label CreateFormTitle(string text)
        {
            return new Label
            {
                Text = text,
                Font = UITheme.SubTitleFont,
                ForeColor = UITheme.TextPrimary,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 8)
            };
        }

        public static Label CreateFormDescription(string text)
        {
            return new Label
            {
                Text = text,
                Font = UITheme.LabelFont,
                ForeColor = UITheme.TextSecondary,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 12)
            };
        }

        public static void AddCardShadow(Panel card, int radius = 12)
        {
            card.BorderStyle = BorderStyle.None;
            card.BackColor = UITheme.CardBackground;
            card.Paint += (sender, e) =>
            {
                UITheme.DrawRoundedBorder(e.Graphics, card.ClientRectangle, UITheme.Border, 1, radius);
                UITheme.DrawCardShadow(e.Graphics, card.ClientRectangle, radius);
            };
        }
    }
}
