namespace Ruoyu.Study.Client.Controls
{
    partial class UclTask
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
            dataGridView = new DataGridView();
            pal_Bottom = new Panel();
            btn_Refresh = new Button();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            pal_Bottom.SuspendLayout();
            SuspendLayout();
            // 
            // dataGridView
            // 
            dataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView.Dock = DockStyle.Fill;
            dataGridView.Location = new Point(0, 0);
            dataGridView.MultiSelect = false;
            dataGridView.Name = "dataGridView";
            dataGridView.ReadOnly = true;
            dataGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView.Size = new Size(668, 333);
            dataGridView.TabIndex = 0;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Refresh);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 333);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(668, 46);
            pal_Bottom.TabIndex = 1;
            // 
            // btn_Refresh
            // 
            btn_Refresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Refresh.Location = new Point(578, 11);
            btn_Refresh.Name = "btn_Refresh";
            btn_Refresh.Size = new Size(75, 23);
            btn_Refresh.TabIndex = 0;
            btn_Refresh.Text = "刷新";
            btn_Refresh.UseVisualStyleBackColor = true;
            btn_Refresh.Click += btn_Refresh_Click;
            // 
            // UclTask
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(dataGridView);
            Controls.Add(pal_Bottom);
            Name = "UclTask";
            Size = new Size(668, 379);
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            pal_Bottom.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dataGridView;
        private Panel pal_Bottom;
        private Button btn_Refresh;
    }
}
