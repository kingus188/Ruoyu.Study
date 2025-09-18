using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client
{
    partial class UclMain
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
            cbx_MyStudent = new ComboBox();
            cbx_Subject = new ComboBox();
            tabControl = new TabControl();
            tabPage1 = new TabPage();
            tabPage2 = new TabPage();
            pal_Top.SuspendLayout();
            tabControl.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(cbx_Subject);
            pal_Top.Controls.Add(cbx_MyStudent);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Margin = new Padding(2);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(688, 46);
            pal_Top.TabIndex = 0;
            // 
            // cbx_MyStudent
            // 
            cbx_MyStudent.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_MyStudent.FormattingEnabled = true;
            cbx_MyStudent.Location = new Point(12, 12);
            cbx_MyStudent.Name = "cbx_MyStudent";
            cbx_MyStudent.Size = new Size(121, 25);
            cbx_MyStudent.TabIndex = 0;
            cbx_MyStudent.SelectedIndexChanged += cbx_MyStudent_SelectedIndexChanged;
            // 
            // cbx_Subject
            // 
            cbx_Subject.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_Subject.FormattingEnabled = true;
            cbx_Subject.Location = new Point(150, 12);
            cbx_Subject.Name = "cbx_Subject";
            cbx_Subject.Size = new Size(121, 25);
            cbx_Subject.TabIndex = 1;
            cbx_Subject.SelectedIndexChanged += cbx_Subject_SelectedIndexChanged;
            // 
            // tabControl
            // 
            tabControl.Controls.Add(tabPage1);
            tabControl.Controls.Add(tabPage2);
            tabControl.Dock = DockStyle.Fill;
            tabControl.Location = new Point(0, 46);
            tabControl.Name = "tabControl";
            tabControl.SelectedIndex = 0;
            tabControl.Size = new Size(688, 435);
            tabControl.TabIndex = 1;
            // 
            // tabPage1
            // 
            tabPage1.Location = new Point(4, 26);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new Padding(3);
            tabPage1.Size = new Size(680, 405);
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
            // UclMain
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tabControl);
            Controls.Add(pal_Top);
            Margin = new Padding(2);
            Name = "UclMain";
            Size = new Size(688, 481);
            pal_Top.ResumeLayout(false);
            tabControl.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Top;
        private ComboBox cbx_MyStudent;
        private ComboBox cbx_Subject;
        private TabControl tabControl;
        private TabPage tabPage1;
        private TabPage tabPage2;
    }
}
