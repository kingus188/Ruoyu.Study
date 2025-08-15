using System.Drawing;
using System.Windows.Forms;

namespace TestWinform
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pal_Bottom = new Panel();
            btn_Select = new Button();
            btn_Call = new Button();
            pictureBox1 = new PictureBox();
            button1 = new Button();
            pal_Bottom.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            SuspendLayout();
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(button1);
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Call);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 404);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(800, 46);
            pal_Bottom.TabIndex = 0;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Select.Location = new Point(632, 11);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new Size(75, 23);
            btn_Select.TabIndex = 1;
            btn_Select.Text = "Select";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Call
            // 
            btn_Call.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Call.Location = new Point(713, 11);
            btn_Call.Name = "btn_Call";
            btn_Call.Size = new Size(75, 23);
            btn_Call.TabIndex = 0;
            btn_Call.Text = "Run";
            btn_Call.UseVisualStyleBackColor = true;
            btn_Call.Click += btn_Call_Click;
            // 
            // pictureBox1
            // 
            pictureBox1.Dock = DockStyle.Fill;
            pictureBox1.Location = new Point(0, 0);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new Size(800, 404);
            pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBox1.TabIndex = 1;
            pictureBox1.TabStop = false;
            // 
            // button1
            // 
            button1.Location = new Point(12, 11);
            button1.Name = "button1";
            button1.Size = new Size(75, 23);
            button1.TabIndex = 2;
            button1.Text = "button1";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(pictureBox1);
            Controls.Add(pal_Bottom);
            Name = "Form1";
            Text = "Form1";
            pal_Bottom.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Bottom;
        private Button btn_Select;
        private Button btn_Call;
        private PictureBox pictureBox1;
        private Button button1;
    }
}
