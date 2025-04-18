namespace Ruoyu.Study.Client.Forms
{
    partial class ImageForm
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
            btn_Wrong = new Button();
            btn_Select = new Button();
            btn_Ok = new Button();
            pal_Content = new Panel();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_Bottom.SuspendLayout();
            pal_Content.SuspendLayout();
            SuspendLayout();
            // 
            // picBox
            // 
            picBox.Location = new Point(0, 0);
            picBox.Margin = new Padding(2);
            picBox.Name = "picBox";
            picBox.Size = new Size(228, 125);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_Bottom
            // 
            pal_Bottom.BackColor = SystemColors.ControlLight;
            pal_Bottom.Controls.Add(btn_Source);
            pal_Bottom.Controls.Add(btn_Wrong);
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Ok);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 165);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(344, 46);
            pal_Bottom.TabIndex = 1;
            // 
            // btn_Source
            // 
            btn_Source.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Source.Location = new Point(95, 12);
            btn_Source.Name = "btn_Source";
            btn_Source.Size = new Size(75, 23);
            btn_Source.TabIndex = 3;
            btn_Source.Text = "Source";
            btn_Source.UseVisualStyleBackColor = true;
            btn_Source.Click += btn_Source_Click;
            // 
            // btn_Wrong
            // 
            btn_Wrong.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Wrong.Location = new Point(176, 12);
            btn_Wrong.Name = "btn_Wrong";
            btn_Wrong.Size = new Size(75, 23);
            btn_Wrong.TabIndex = 2;
            btn_Wrong.Text = "Wrong";
            btn_Wrong.UseVisualStyleBackColor = true;
            btn_Wrong.Click += btn_Wrong_Click;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Select.Location = new Point(12, 12);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new Size(75, 23);
            btn_Select.TabIndex = 1;
            btn_Select.Text = "Select";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(257, 12);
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
            pal_Content.Dock = DockStyle.Fill;
            pal_Content.Location = new Point(0, 0);
            pal_Content.Name = "pal_Content";
            pal_Content.Size = new Size(344, 165);
            pal_Content.TabIndex = 2;
            // 
            // ImageForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(344, 211);
            Controls.Add(pal_Content);
            Controls.Add(pal_Bottom);
            Margin = new Padding(2);
            Name = "ImageForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ImageForm";
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_Bottom.ResumeLayout(false);
            pal_Content.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private PictureBox picBox;
        private Panel pal_Bottom;
        private Button btn_Ok;
        private Panel pal_Content;
        private Button btn_Select;
        private Button btn_Wrong;
        private Button btn_Source;
    }
}