using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    partial class CommentsForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            textBox = new TextBox();
            pal_buttom = new Panel();
            btn_Ok = new Button();
            pal_buttom.SuspendLayout();
            SuspendLayout();
            // 
            // textBox
            // 
            textBox.Dock = DockStyle.Fill;
            textBox.Location = new Point(0, 0);
            textBox.Multiline = true;
            textBox.Name = "textBox";
            textBox.Size = new Size(414, 105);
            textBox.TabIndex = 0;
            textBox.MouseDown += textBox_MouseDown;
            // 
            // pal_buttom
            // 
            pal_buttom.BackColor = SystemColors.ControlLight;
            pal_buttom.Controls.Add(btn_Ok);
            pal_buttom.Dock = DockStyle.Bottom;
            pal_buttom.Location = new Point(0, 105);
            pal_buttom.Name = "pal_buttom";
            pal_buttom.Size = new Size(414, 46);
            pal_buttom.TabIndex = 2;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(327, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new Size(75, 23);
            btn_Ok.TabIndex = 1;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // CommentsForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(414, 151);
            Controls.Add(textBox);
            Controls.Add(pal_buttom);
            MinimumSize = new Size(430, 190);
            Name = "CommentsForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "CommentsForm";
            pal_buttom.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TextBox textBox;
        private Panel pal_buttom;
        private Button btn_Ok;
    }
}