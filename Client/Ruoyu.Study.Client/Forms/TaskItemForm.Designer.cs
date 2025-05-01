using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    partial class TaskItemForm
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
            picBox = new PictureBox();
            pal_Bottom = new Panel();
            btn_Source = new Button();
            btn_Function = new Button();
            btn_Ok = new Button();
            pal_Content = new Panel();
            pal_Comments = new Panel();
            textBox = new TextBox();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Bottom.SuspendLayout();
            pal_Content.SuspendLayout();
            pal_Comments.SuspendLayout();
            SuspendLayout();
            // 
            // picBox
            // 
            picBox.Location = new Point(8, 8);
            picBox.Margin = new Padding(2);
            picBox.Name = "picBox";
            picBox.Size = new Size(173, 28);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Bottom
            // 
            pal_Bottom.BackColor = SystemColors.ControlLight;
            pal_Bottom.Controls.Add(btn_Source);
            pal_Bottom.Controls.Add(btn_Function);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 115);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(259, 46);
            pal_Bottom.TabIndex = 1;
            // 
            // btn_Source
            // 
            btn_Source.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Source.Location = new Point(92, 12);
            btn_Source.Name = "btn_Source";
            btn_Source.Size = new Size(75, 23);
            btn_Source.TabIndex = 3;
            btn_Source.Text = "Source";
            btn_Source.UseVisualStyleBackColor = true;
            btn_Source.Click += btn_Source_Click;
            // 
            // btn_Function
            // 
            btn_Function.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Function.Location = new Point(12, 12);
            btn_Function.Name = "btn_Function";
            btn_Function.Size = new Size(75, 23);
            btn_Function.TabIndex = 2;
            btn_Function.Text = "Function";
            btn_Function.UseVisualStyleBackColor = true;
            btn_Function.Click += btn_Function_Click;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(172, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new Size(75, 23);
            btn_Ok.TabIndex = 0;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // pal_Content
            // 
            pal_Content.AutoScroll = true;
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new Point(7, 8);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new Size(204, 55);
            pal_Content.TabIndex = 2;
            // 
            // pal_Comments
            // 
            pal_Comments.Controls.Add(textBox);
            pal_Comments.Dock = DockStyle.Bottom;
            pal_Comments.Location = new Point(0, 69);
            pal_Comments.Name = "pal_Comments";
            pal_Comments.Size = new Size(259, 46);
            pal_Comments.TabIndex = 3;
            // 
            // textBox
            // 
            textBox.Dock = DockStyle.Fill;
            textBox.Location = new Point(0, 0);
            textBox.Multiline = true;
            textBox.Name = "textBox";
            textBox.ReadOnly = true;
            textBox.ScrollBars = ScrollBars.Vertical;
            textBox.Size = new Size(259, 46);
            textBox.TabIndex = 0;
            // 
            // TeacherCheckForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(259, 161);
            Controls.Add(pal_Content);
            Controls.Add(pal_Comments);
            Controls.Add(pal_Bottom);
            Margin = new Padding(2);
            Name = "TeacherCheckForm";
            StartPosition = FormStartPosition.CenterParent;
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Bottom.ResumeLayout(false);
            pal_Content.ResumeLayout(false);
            pal_Comments.ResumeLayout(false);
            pal_Comments.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private PictureBox picBox;
        private Panel pal_Bottom;
        private Button btn_Ok;
        private Panel pal_Content;
        private Button btn_Function;
        private Button btn_Source;
        private Panel pal_Comments;
        private TextBox textBox;
    }
}