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
    }
}
