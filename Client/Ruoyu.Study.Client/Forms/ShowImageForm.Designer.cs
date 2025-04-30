using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    partial class ShowImageForm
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
            pal_Content = new Panel();
            picBox = new PictureBox();
            pal_Bottom = new Panel();
            btn_Select = new Button();
            btn_Ok = new Button();
            pal_Content.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Bottom.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Content
            // 
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new Point(6, 7);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new Size(149, 51);
            pal_Content.TabIndex = 3;
            // 
            // picBox
            // 
            picBox.Location = new Point(11, 10);
            picBox.Name = "picBox";
            picBox.Size = new Size(70, 30);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 65);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(184, 46);
            pal_Bottom.TabIndex = 2;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Select.Location = new Point(12, 12);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new Size(75, 23);
            btn_Select.TabIndex = 4;
            btn_Select.Text = "选取";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(97, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new Size(75, 23);
            btn_Ok.TabIndex = 1;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // ShowImageForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(184, 111);
            Controls.Add(pal_Content);
            Controls.Add(pal_Bottom);
            Name = "ShowImageForm";
            StartPosition = FormStartPosition.CenterParent;
            pal_Content.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Bottom.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Content;
        private PictureBox picBox;
        private Panel pal_Bottom;
        private Button btn_Ok;
        private Button btn_Select;
    }
}