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
            tab_Performance = new TabPage();
            tabPage2 = new TabPage();
            uclPerformance1 = new UclPerformance();
            tabControl.SuspendLayout();
            tab_Performance.SuspendLayout();
            SuspendLayout();
            // 
            // tabControl
            // 
            tabControl.Controls.Add(tab_Performance);
            tabControl.Controls.Add(tabPage2);
            tabControl.Dock = DockStyle.Fill;
            tabControl.Location = new Point(0, 0);
            tabControl.Name = "tabControl";
            tabControl.SelectedIndex = 0;
            tabControl.Size = new Size(867, 516);
            tabControl.TabIndex = 0;
            // 
            // tab_Performance
            // 
            tab_Performance.Controls.Add(uclPerformance1);
            tab_Performance.Location = new Point(4, 26);
            tab_Performance.Name = "tab_Performance";
            tab_Performance.Padding = new Padding(3);
            tab_Performance.Size = new Size(859, 486);
            tab_Performance.TabIndex = 0;
            tab_Performance.Text = "Performance";
            tab_Performance.UseVisualStyleBackColor = true;
            // 
            // tabPage2
            // 
            tabPage2.Location = new Point(4, 26);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(3);
            tabPage2.Size = new Size(859, 486);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "tabPage2";
            tabPage2.UseVisualStyleBackColor = true;
            // 
            // uclPerformance1
            // 
            uclPerformance1.Dock = DockStyle.Fill;
            uclPerformance1.Location = new Point(3, 3);
            uclPerformance1.Name = "uclPerformance1";
            uclPerformance1.Size = new Size(853, 480);
            uclPerformance1.TabIndex = 0;
            // 
            // UclSwimAdmin
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tabControl);
            Name = "UclSwimAdmin";
            Size = new Size(867, 516);
            tabControl.ResumeLayout(false);
            tab_Performance.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TabControl tabControl;
        private TabPage tab_Performance;
        private TabPage tabPage2;
        private UclPerformance uclPerformance1;
    }
}
