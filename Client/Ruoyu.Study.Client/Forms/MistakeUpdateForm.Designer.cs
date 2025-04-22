namespace Ruoyu.Study.Client.Forms
{
    partial class MistakeUpdateForm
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
            picBox = new System.Windows.Forms.PictureBox();
            pal_Content = new System.Windows.Forms.Panel();
            pal_Bottom = new System.Windows.Forms.Panel();
            cbx_ImgLogs = new System.Windows.Forms.ComboBox();
            btn_Ok = new System.Windows.Forms.Button();
            btn_Select = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Content.SuspendLayout();
            pal_Bottom.SuspendLayout();
            SuspendLayout();
            // 
            // picBox
            // 
            picBox.Location = new System.Drawing.Point(8, 9);
            picBox.Name = "picBox";
            picBox.Size = new System.Drawing.Size(240, 29);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Content
            // 
            pal_Content.Controls.Add(picBox);
            pal_Content.Location = new System.Drawing.Point(7, 6);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new System.Drawing.Size(282, 51);
            pal_Content.TabIndex = 3;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(cbx_ImgLogs);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            pal_Bottom.Location = new System.Drawing.Point(0, 61);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new System.Drawing.Size(623, 46);
            pal_Bottom.TabIndex = 2;
            // 
            // cbx_ImgLogs
            // 
            cbx_ImgLogs.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cbx_ImgLogs.FormattingEnabled = true;
            cbx_ImgLogs.Location = new System.Drawing.Point(12, 11);
            cbx_ImgLogs.Name = "cbx_ImgLogs";
            cbx_ImgLogs.Size = new System.Drawing.Size(196, 25);
            cbx_ImgLogs.TabIndex = 3;
            cbx_ImgLogs.SelectedIndexChanged += cbx_ImgLogs_SelectedIndexChanged;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            btn_Ok.Location = new System.Drawing.Point(536, 12);
            btn_Ok.Name = "btn_Ok";
            btn_Ok.Size = new System.Drawing.Size(75, 23);
            btn_Ok.TabIndex = 2;
            btn_Ok.Text = "OK";
            btn_Ok.UseVisualStyleBackColor = true;
            btn_Ok.Click += btn_Ok_Click;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
            btn_Select.Location = new System.Drawing.Point(316, 12);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new System.Drawing.Size(75, 23);
            btn_Select.TabIndex = 4;
            btn_Select.Text = "Select";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // MistakeUpdateForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(623, 107);
            Controls.Add(pal_Content);
            Controls.Add(pal_Bottom);
            Name = "MistakeUpdateForm";
            Text = "MistakeUpdateForm";
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Content.ResumeLayout(false);
            pal_Bottom.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.PictureBox picBox;
        private System.Windows.Forms.Panel pal_Content;
        private System.Windows.Forms.Panel pal_Bottom;
        private System.Windows.Forms.Button btn_Ok;
        private System.Windows.Forms.ComboBox cbx_ImgLogs;
        private System.Windows.Forms.Button btn_Select;
    }
}