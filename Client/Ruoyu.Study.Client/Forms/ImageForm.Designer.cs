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
            ((System.ComponentModel.ISupportInitialize)picBox).BeginInit();
            SuspendLayout();
            // 
            // picBox
            // 
            picBox.Dock = DockStyle.Fill;
            picBox.Location = new Point(0, 0);
            picBox.Margin = new Padding(2);
            picBox.Name = "picBox";
            picBox.Size = new Size(509, 276);
            picBox.TabIndex = 0;
            picBox.TabStop = false;
            // 
            // pal_buttom
            // 
            pal_buttom.Dock = DockStyle.Bottom;
            pal_buttom.Location = new Point(0, 276);
            pal_buttom.Name = "pal_buttom";
            pal_buttom.Size = new Size(509, 43);
            pal_buttom.TabIndex = 1;
            // 
            // ImageForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(509, 319);
            Controls.Add(picBox);
            Controls.Add(pal_buttom);
            Margin = new Padding(2);
            Name = "ImageForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "ImageForm";
            ((System.ComponentModel.ISupportInitialize)picBox).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private PictureBox picBox;
        private Panel pal_buttom;
    }
}