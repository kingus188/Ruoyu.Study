namespace Ruoyu.Study.Client.Forms.Question
{
    partial class QuestionUploadForm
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
            pal_Content = new System.Windows.Forms.Panel();
            picBox = new System.Windows.Forms.PictureBox();
            pal_Bottom = new System.Windows.Forms.Panel();
            btn_Select = new System.Windows.Forms.Button();
            btn_Ok = new System.Windows.Forms.Button();
            txt_Content = new System.Windows.Forms.RichTextBox();
            pal_Content.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Bottom.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Content
            // 
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new System.Drawing.Point(6, 4);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new System.Drawing.Size(149, 51);
            pal_Content.TabIndex = 5;
            // 
            // picBox
            // 
            picBox.Location = new System.Drawing.Point(11, 10);
            picBox.Name = "picBox";
            picBox.Size = new System.Drawing.Size(70, 30);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            pal_Bottom.Location = new System.Drawing.Point(0, 125);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new System.Drawing.Size(284, 46);
            pal_Bottom.TabIndex = 4;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
            btn_Select.Location = new System.Drawing.Point(12, 12);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new System.Drawing.Size(75, 23);
            btn_Select.TabIndex = 4;
            btn_Select.Text = "题目图片";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            btn_Ok.Location = new System.Drawing.Point(197, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new System.Drawing.Size(75, 23);
            btn_Ok.TabIndex = 1;
            btn_Ok.Text = "提交";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // txt_Content
            // 
            txt_Content.Dock = System.Windows.Forms.DockStyle.Bottom;
            txt_Content.Location = new System.Drawing.Point(0, 75);
            txt_Content.Name = "txt_Content";
            txt_Content.Size = new System.Drawing.Size(284, 50);
            txt_Content.TabIndex = 6;
            txt_Content.Text = "";
            // 
            // QuestionUploadForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(284, 171);
            Controls.Add(pal_Content);
            Controls.Add(txt_Content);
            Controls.Add(pal_Bottom);
            Name = "QuestionUploadForm";
            Text = "QuestionUploadForm";
            pal_Content.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Bottom.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel pal_Content;
        private System.Windows.Forms.PictureBox picBox;
        private System.Windows.Forms.Panel pal_Bottom;
        private System.Windows.Forms.Button btn_Select;
        private System.Windows.Forms.Button btn_Ok;
        private System.Windows.Forms.RichTextBox txt_Content;
    }
}
