using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    partial class TaskCommitForm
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
            btn_Source = new Button();
            btn_Select = new Button();
            btn_Ok = new Button();
            pal_Content = new Panel();
            picBox = new PictureBox();
            pal_Comments = new Panel();
            textBox = new TextBox();
            pal_Bottom.SuspendLayout();
            pal_Content.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Comments.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Source);
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 125);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(259, 46);
            pal_Bottom.TabIndex = 0;
            // 
            // btn_Source
            // 
            btn_Source.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Source.Location = new Point(93, 12);
            btn_Source.Name = "btn_Source";
            btn_Source.Size = new Size(75, 23);
            btn_Source.TabIndex = 4;
            btn_Source.Text = "Source";
            btn_Source.UseVisualStyleBackColor = true;
            btn_Source.Click += btn_Source_Click;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Select.Location = new Point(12, 12);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new Size(75, 23);
            btn_Select.TabIndex = 3;
            btn_Select.Text = "Select";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(172, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new Size(75, 23);
            btn_Ok.TabIndex = 2;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // pal_Content
            // 
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new Point(7, 7);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new Size(223, 67);
            pal_Content.TabIndex = 1;
            // 
            // picBox
            // 
            picBox.Location = new Point(9, 10);
            picBox.Name = "picBox";
            picBox.Size = new Size(194, 49);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Comments
            // 
            pal_Comments.Controls.Add(textBox);
            pal_Comments.Dock = DockStyle.Bottom;
            pal_Comments.Location = new Point(0, 79);
            pal_Comments.Name = "pal_Comments";
            pal_Comments.Size = new Size(259, 46);
            pal_Comments.TabIndex = 4;
            // 
            // textBox
            // 
            textBox.Dock = DockStyle.Fill;
            textBox.Location = new Point(0, 0);
            textBox.Multiline = true;
            textBox.Name = "textBox";
            textBox.ScrollBars = ScrollBars.Vertical;
            textBox.Size = new Size(259, 46);
            textBox.TabIndex = 0;
            // 
            // TaskCommitForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(259, 171);
            Controls.Add(pal_Content);
            Controls.Add(pal_Comments);
            Controls.Add(pal_Bottom);
            Name = "TaskCommitForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "CommitImageForm";
            pal_Bottom.ResumeLayout(false);
            pal_Content.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Comments.ResumeLayout(false);
            pal_Comments.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Bottom;
        private Button btn_Select;
        private Button btn_Ok;
        private Panel pal_Content;
        private PictureBox picBox;
        private Button btn_Source;
        private Panel pal_Comments;
        private TextBox textBox;
    }
}