namespace Ruoyu.Study.Client.Controls
{
    partial class UclTeacher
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

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pal_Top = new Panel();
            btn_SetStu = new Button();
            cbx_MyStudent = new ComboBox();
            tabControl = new TabControl();
            tabPage1 = new TabPage();
            tabPage2 = new TabPage();
            pal_Top.SuspendLayout();
            tabControl.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(btn_SetStu);
            pal_Top.Controls.Add(cbx_MyStudent);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Margin = new Padding(2);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(688, 58);
            pal_Top.TabIndex = 0;
            // 
            // btn_SetStu
            // 
            btn_SetStu.Location = new Point(151, 16);
            btn_SetStu.Name = "btn_SetStu";
            btn_SetStu.Size = new Size(75, 23);
            btn_SetStu.TabIndex = 1;
            btn_SetStu.Text = "Set";
            btn_SetStu.UseVisualStyleBackColor = true;
            btn_SetStu.Click += btn_SetStu_Click;
            // 
            // cbx_MyStudent
            // 
            cbx_MyStudent.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_MyStudent.FormattingEnabled = true;
            cbx_MyStudent.Location = new Point(15, 16);
            cbx_MyStudent.Name = "cbx_MyStudent";
            cbx_MyStudent.Size = new Size(121, 25);
            cbx_MyStudent.TabIndex = 0;
            // 
            // tabControl
            // 
            tabControl.Controls.Add(tabPage1);
            tabControl.Controls.Add(tabPage2);
            tabControl.Dock = DockStyle.Fill;
            tabControl.Location = new Point(0, 58);
            tabControl.Name = "tabControl";
            tabControl.SelectedIndex = 0;
            tabControl.Size = new Size(688, 423);
            tabControl.TabIndex = 1;
            // 
            // tabPage1
            // 
            tabPage1.Location = new Point(4, 26);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new Padding(3);
            tabPage1.Size = new Size(680, 393);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "tabPage1";
            tabPage1.UseVisualStyleBackColor = true;
            // 
            // tabPage2
            // 
            tabPage2.Location = new Point(4, 26);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(3);
            tabPage2.Size = new Size(680, 393);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "tabPage2";
            tabPage2.UseVisualStyleBackColor = true;
            // 
            // ucl_Main
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tabControl);
            Controls.Add(pal_Top);
            Margin = new Padding(2);
            Name = "ucl_Main";
            Size = new Size(688, 481);
            pal_Top.ResumeLayout(false);
            tabControl.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Top;
        private ComboBox cbx_MyStudent;
        private Button btn_SetStu;
        private TabControl tabControl;
        private TabPage tabPage1;
        private TabPage tabPage2;
    }
}
