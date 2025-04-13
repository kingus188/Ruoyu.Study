namespace Ruoyu.Client.Study.AdminTool.Forms
{
    partial class MistakeForm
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
            btn_Select = new Button();
            btn_Add = new Button();
            pic_Box = new PictureBox();
            pal_Bottom.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pic_Box).BeginInit();
            SuspendLayout();
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Select);
            pal_Bottom.Controls.Add(btn_Add);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 551);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(1073, 92);
            pal_Bottom.TabIndex = 0;
            // 
            // btn_Select
            // 
            btn_Select.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Select.Location = new Point(23, 23);
            btn_Select.Name = "btn_Select";
            btn_Select.Size = new Size(150, 46);
            btn_Select.TabIndex = 1;
            btn_Select.Text = "Select";
            btn_Select.UseVisualStyleBackColor = true;
            btn_Select.Click += btn_Select_Click;
            // 
            // btn_Add
            // 
            btn_Add.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Add.Location = new Point(895, 23);
            btn_Add.Name = "btn_Add";
            btn_Add.Size = new Size(150, 46);
            btn_Add.TabIndex = 0;
            btn_Add.Text = "Add";
            btn_Add.UseVisualStyleBackColor = true;
            btn_Add.Click += btn_Add_Click;
            // 
            // pic_Box
            // 
            pic_Box.Dock = DockStyle.Fill;
            pic_Box.Location = new Point(0, 0);
            pic_Box.Name = "pic_Box";
            pic_Box.Size = new Size(1073, 551);
            pic_Box.TabIndex = 1;
            pic_Box.TabStop = false;
            // 
            // MistakeForm
            // 
            AutoScaleDimensions = new SizeF(14F, 31F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1073, 643);
            Controls.Add(pic_Box);
            Controls.Add(pal_Bottom);
            Name = "MistakeForm";
            Text = "MistakeForm";
            pal_Bottom.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)pic_Box).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Bottom;
        private Button btn_Select;
        private Button btn_Add;
        private PictureBox pic_Box;
    }
}