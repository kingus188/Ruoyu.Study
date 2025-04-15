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
            pal_buttom = new Panel();
            btn_Ok = new Button();
            pal_Content = new Panel();
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            pal_buttom.SuspendLayout();
            pal_Content.SuspendLayout();
            SuspendLayout();
            // 
            // picBox
            // 
            picBox.Location = new Point(0, 0);
            picBox.Margin = new Padding(2);
            picBox.Name = "picBox";
            picBox.Size = new Size(806, 459);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_buttom
            // 
            pal_buttom.BackColor = SystemColors.ControlLight;
            pal_buttom.Controls.Add(btn_Ok);
            pal_buttom.Dock = DockStyle.Bottom;
            pal_buttom.Location = new Point(0, 683);
            pal_buttom.Name = "pal_buttom";
            pal_buttom.Size = new Size(1008, 46);
            pal_buttom.TabIndex = 1;
            // 
            // btn_Ok
            // 
            btn_Ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Ok.Location = new Point(921, 12);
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
            pal_Content.Size = new Size(1008, 683);
            pal_Content.TabIndex = 2;
            // 
            // ImageForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1008, 729);
            Controls.Add(pal_Content);
            Controls.Add(pal_buttom);
            Margin = new Padding(2);
            Name = "ImageForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ImageForm";
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            pal_buttom.ResumeLayout(false);
            pal_Content.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private PictureBox picBox;
        private Panel pal_buttom;
        private Button btn_Ok;
        private Panel pal_Content;
    }
}