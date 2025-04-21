using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    partial class MistakeImageForm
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
            pal_Bottom = new Panel();
            btn_Ok = new Button();
            pal_Content = new Panel();
            picBox = new PictureBox();
            pal_Bottom.SuspendLayout();
            pal_Content.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            SuspendLayout();
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 404);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(800, 46);
            pal_Bottom.TabIndex = 0;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(713, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new Size(75, 23);
            btn_Ok.TabIndex = 1;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // pal_Content
            // 
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new Point(32, 30);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new Size(573, 292);
            pal_Content.TabIndex = 1;
            // 
            // picBox
            // 
            picBox.Location = new Point(33, 27);
            picBox.Name = "picBox";
            picBox.Size = new Size(240, 179);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // MistakeImageForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(pal_Content);
            Controls.Add(pal_Bottom);
            Name = "MistakeImageForm";
            Text = "MistakeImageForm";
            pal_Bottom.ResumeLayout(false);
            pal_Content.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Bottom;
        private Panel pal_Content;
        private PictureBox picBox;
        private Button btn_Ok;
    }
}