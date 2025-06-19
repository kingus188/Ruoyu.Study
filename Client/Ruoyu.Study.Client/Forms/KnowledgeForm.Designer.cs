namespace Ruoyu.Study.Client.Forms
{
    partial class KnowledgeForm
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
            lbl_Name = new System.Windows.Forms.Label();
            txt_Name = new System.Windows.Forms.TextBox();
            lbl_Description = new System.Windows.Forms.Label();
            txt_Description = new System.Windows.Forms.TextBox();
            label1 = new System.Windows.Forms.Label();
            comboBox1 = new System.Windows.Forms.ComboBox();
            label2 = new System.Windows.Forms.Label();
            comboBox2 = new System.Windows.Forms.ComboBox();
            SuspendLayout();
            // 
            // lbl_Name
            // 
            lbl_Name.AutoSize = true;
            lbl_Name.Location = new System.Drawing.Point(26, 23);
            lbl_Name.Name = "lbl_Name";
            lbl_Name.Size = new System.Drawing.Size(44, 17);
            lbl_Name.TabIndex = 0;
            lbl_Name.Text = "名称：";
            // 
            // txt_Name
            // 
            txt_Name.Location = new System.Drawing.Point(75, 17);
            txt_Name.Name = "txt_Name";
            txt_Name.Size = new System.Drawing.Size(132, 23);
            txt_Name.TabIndex = 1;
            // 
            // lbl_Description
            // 
            lbl_Description.AutoSize = true;
            lbl_Description.Location = new System.Drawing.Point(26, 56);
            lbl_Description.Name = "lbl_Description";
            lbl_Description.Size = new System.Drawing.Size(44, 17);
            lbl_Description.TabIndex = 2;
            lbl_Description.Text = "描述：";
            // 
            // txt_Description
            // 
            txt_Description.Location = new System.Drawing.Point(76, 53);
            txt_Description.Name = "txt_Description";
            txt_Description.Size = new System.Drawing.Size(132, 23);
            txt_Description.TabIndex = 3;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new System.Drawing.Point(26, 96);
            label1.Name = "label1";
            label1.Size = new System.Drawing.Size(44, 17);
            label1.TabIndex = 4;
            label1.Text = "科目：";
            // 
            // comboBox1
            // 
            comboBox1.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            comboBox1.FormattingEnabled = true;
            comboBox1.Location = new System.Drawing.Point(75, 96);
            comboBox1.Name = "comboBox1";
            comboBox1.Size = new System.Drawing.Size(126, 25);
            comboBox1.TabIndex = 5;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new System.Drawing.Point(26, 148);
            label2.Name = "label2";
            label2.Size = new System.Drawing.Size(44, 17);
            label2.TabIndex = 6;
            label2.Text = "年级：";
            // 
            // comboBox2
            // 
            comboBox2.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            comboBox2.FormattingEnabled = true;
            comboBox2.Location = new System.Drawing.Point(75, 145);
            comboBox2.Name = "comboBox2";
            comboBox2.Size = new System.Drawing.Size(126, 25);
            comboBox2.TabIndex = 7;
            // 
            // KnowledgeForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(239, 273);
            Controls.Add(comboBox2);
            Controls.Add(label2);
            Controls.Add(comboBox1);
            Controls.Add(label1);
            Controls.Add(txt_Description);
            Controls.Add(lbl_Description);
            Controls.Add(txt_Name);
            Controls.Add(lbl_Name);
            Name = "KnowledgeForm";
            Text = "KnowledgeForm";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label lbl_Name;
        private System.Windows.Forms.TextBox txt_Name;
        private System.Windows.Forms.Label lbl_Description;
        private System.Windows.Forms.TextBox txt_Description;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.ComboBox comboBox1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.ComboBox comboBox2;
    }
}