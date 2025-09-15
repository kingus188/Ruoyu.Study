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
            btn_InfoUpdate = new System.Windows.Forms.Button();
            btn_Commit = new System.Windows.Forms.Button();
            btn_Upload = new System.Windows.Forms.Button();
            cbx_ImgLogs = new System.Windows.Forms.ComboBox();
            pal_Right = new System.Windows.Forms.Panel();
            btn_Erase = new System.Windows.Forms.Button();
            btn_Enhance = new System.Windows.Forms.Button();
            panel1 = new System.Windows.Forms.Panel();
            btn_Right = new System.Windows.Forms.Button();
            btn_Left = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Content.SuspendLayout();
            pal_Bottom.SuspendLayout();
            pal_Right.SuspendLayout();
            panel1.SuspendLayout();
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
            pal_Bottom.Controls.Add(btn_InfoUpdate);
            pal_Bottom.Controls.Add(btn_Commit);
            pal_Bottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            pal_Bottom.Location = new System.Drawing.Point(0, 108);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new System.Drawing.Size(518, 46);
            pal_Bottom.TabIndex = 2;
            // 
            // btn_InfoUpdate
            // 
            btn_InfoUpdate.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
            btn_InfoUpdate.Location = new System.Drawing.Point(7, 12);
            btn_InfoUpdate.Name = "btn_InfoUpdate";
            btn_InfoUpdate.Size = new System.Drawing.Size(75, 23);
            btn_InfoUpdate.TabIndex = 3;
            btn_InfoUpdate.Text = "信息修改";
            btn_InfoUpdate.UseVisualStyleBackColor = true;
            btn_InfoUpdate.Click += btn_InfoUpdate_Click;
            // 
            // btn_Commit
            // 
            btn_Commit.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            btn_Commit.Location = new System.Drawing.Point(431, 12);
            btn_Commit.Name = "btn_Commit";
            btn_Commit.Size = new System.Drawing.Size(75, 23);
            btn_Commit.TabIndex = 2;
            btn_Commit.Text = "提交题库";
            btn_Commit.UseVisualStyleBackColor = true;
            btn_Commit.Click += btn_Commit_Click;
            // 
            // btn_Upload
            // 
            btn_Upload.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btn_Upload.Location = new System.Drawing.Point(134, 76);
            btn_Upload.Name = "btn_Upload";
            btn_Upload.Size = new System.Drawing.Size(75, 23);
            btn_Upload.TabIndex = 4;
            btn_Upload.Text = "手动处理";
            btn_Upload.UseVisualStyleBackColor = true;
            btn_Upload.Click += btn_Upload_Click;
            // 
            // cbx_ImgLogs
            // 
            cbx_ImgLogs.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            cbx_ImgLogs.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cbx_ImgLogs.FormattingEnabled = true;
            cbx_ImgLogs.Location = new System.Drawing.Point(13, 12);
            cbx_ImgLogs.Name = "cbx_ImgLogs";
            cbx_ImgLogs.Size = new System.Drawing.Size(196, 25);
            cbx_ImgLogs.TabIndex = 3;
            cbx_ImgLogs.SelectedIndexChanged += cbx_ImgLogs_SelectedIndexChanged;
            // 
            // pal_Right
            // 
            pal_Right.Controls.Add(btn_Erase);
            pal_Right.Controls.Add(btn_Enhance);
            pal_Right.Controls.Add(btn_Upload);
            pal_Right.Controls.Add(cbx_ImgLogs);
            pal_Right.Dock = System.Windows.Forms.DockStyle.Right;
            pal_Right.Location = new System.Drawing.Point(297, 0);
            pal_Right.Name = "pal_Right";
            pal_Right.Size = new System.Drawing.Size(221, 108);
            pal_Right.TabIndex = 4;
            // 
            // btn_Erase
            // 
            btn_Erase.Location = new System.Drawing.Point(13, 43);
            btn_Erase.Name = "btn_Erase";
            btn_Erase.Size = new System.Drawing.Size(75, 23);
            btn_Erase.TabIndex = 6;
            btn_Erase.Text = "笔迹消除";
            btn_Erase.UseVisualStyleBackColor = true;
            btn_Erase.Click += btn_Erase_Click;
            // 
            // btn_Enhance
            // 
            btn_Enhance.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btn_Enhance.Location = new System.Drawing.Point(134, 43);
            btn_Enhance.Name = "btn_Enhance";
            btn_Enhance.Size = new System.Drawing.Size(75, 23);
            btn_Enhance.TabIndex = 5;
            btn_Enhance.Text = "平整黑白";
            btn_Enhance.UseVisualStyleBackColor = true;
            btn_Enhance.Click += btn_Enhance_Click;
            // 
            // panel1
            // 
            panel1.Controls.Add(btn_Right);
            panel1.Controls.Add(btn_Left);
            panel1.Dock = System.Windows.Forms.DockStyle.Bottom;
            panel1.Location = new System.Drawing.Point(0, 68);
            panel1.Name = "panel1";
            panel1.Size = new System.Drawing.Size(297, 40);
            panel1.TabIndex = 5;
            // 
            // btn_Right
            // 
            btn_Right.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right;
            btn_Right.Location = new System.Drawing.Point(214, 8);
            btn_Right.Name = "btn_Right";
            btn_Right.Size = new System.Drawing.Size(75, 23);
            btn_Right.TabIndex = 6;
            btn_Right.Text = "右转";
            btn_Right.UseVisualStyleBackColor = true;
            btn_Right.Click += btn_Right_Click;
            // 
            // btn_Left
            // 
            btn_Left.Anchor = System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left;
            btn_Left.Location = new System.Drawing.Point(7, 8);
            btn_Left.Name = "btn_Left";
            btn_Left.Size = new System.Drawing.Size(75, 23);
            btn_Left.TabIndex = 5;
            btn_Left.Text = "左转";
            btn_Left.UseVisualStyleBackColor = true;
            btn_Left.Click += btn_Left_Click;
            // 
            // MistakeUpdateForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(518, 154);
            Controls.Add(pal_Content);
            Controls.Add(panel1);
            Controls.Add(pal_Right);
            Controls.Add(pal_Bottom);
            Name = "MistakeUpdateForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "MistakeUpdateForm";
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Content.ResumeLayout(false);
            pal_Bottom.ResumeLayout(false);
            pal_Right.ResumeLayout(false);
            panel1.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.PictureBox picBox;
        private System.Windows.Forms.Panel pal_Content;
        private System.Windows.Forms.Panel pal_Bottom;
        private System.Windows.Forms.Button btn_Commit;
        private System.Windows.Forms.ComboBox cbx_ImgLogs;
        private System.Windows.Forms.Button btn_Upload;
        private System.Windows.Forms.Panel pal_Right;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Button btn_Right;
        private System.Windows.Forms.Button btn_Left;
        private System.Windows.Forms.Button btn_Erase;
        private System.Windows.Forms.Button btn_Enhance;
        private System.Windows.Forms.Button btn_InfoUpdate;
    }
}