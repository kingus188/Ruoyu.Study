using Ruoyu.Client.Study.AdminTool.Controls;

namespace Ruoyu.Client.Study.AdminTool
{
    partial class UclStudyAdmin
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
            tabControl = new TabControl();
            tab_Mistake = new TabPage();
            uclMistake = new UclMistake();
            tabPage2 = new TabPage();
            tabControl.SuspendLayout();
            tab_Mistake.SuspendLayout();
            SuspendLayout();
            // 
            // tabControl
            // 
            tabControl.Controls.Add(tab_Mistake);
            tabControl.Controls.Add(tabPage2);
            tabControl.Dock = DockStyle.Fill;
            tabControl.Location = new Point(0, 0);
            tabControl.Margin = new Padding(6, 5, 6, 5);
            tabControl.Name = "tabControl";
            tabControl.SelectedIndex = 0;
            tabControl.Size = new Size(1734, 941);
            tabControl.TabIndex = 0;
            // 
            // tab_Mistake
            // 
            tab_Mistake.Controls.Add(uclMistake);
            tab_Mistake.Location = new Point(8, 45);
            tab_Mistake.Margin = new Padding(6, 5, 6, 5);
            tab_Mistake.Name = "tab_Mistake";
            tab_Mistake.Padding = new Padding(6, 5, 6, 5);
            tab_Mistake.Size = new Size(1718, 888);
            tab_Mistake.TabIndex = 0;
            tab_Mistake.Text = "Mistake";
            tab_Mistake.UseVisualStyleBackColor = true;
            // 
            // uclMistake
            // 
            uclMistake.Dock = DockStyle.Fill;
            uclMistake.Location = new Point(6, 5);
            uclMistake.Name = "uclMistake";
            uclMistake.Size = new Size(1706, 878);
            uclMistake.TabIndex = 0;
            // 
            // tabPage2
            // 
            tabPage2.Location = new Point(8, 45);
            tabPage2.Margin = new Padding(6, 5, 6, 5);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(6, 5, 6, 5);
            tabPage2.Size = new Size(1718, 888);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "tabPage2";
            tabPage2.UseVisualStyleBackColor = true;
            // 
            // UclStudyAdmin
            // 
            AutoScaleDimensions = new SizeF(14F, 31F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tabControl);
            Margin = new Padding(6, 5, 6, 5);
            Name = "UclStudyAdmin";
            Size = new Size(1734, 941);
            tabControl.ResumeLayout(false);
            tab_Mistake.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TabControl tabControl;
        private TabPage tab_Mistake;
        private TabPage tabPage2;
        private UclMistake uclMistake;
    }
}
