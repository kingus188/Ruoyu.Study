namespace Ruoyu.Study.Client.Controls
{
    partial class UclQuestion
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
            pal_Top = new System.Windows.Forms.Panel();
            btn_Query = new System.Windows.Forms.Button();
            dataGridView = new System.Windows.Forms.DataGridView();
            pal_Top.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            SuspendLayout();
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(btn_Query);
            pal_Top.Dock = System.Windows.Forms.DockStyle.Top;
            pal_Top.Location = new System.Drawing.Point(0, 0);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new System.Drawing.Size(579, 46);
            pal_Top.TabIndex = 0;
            // 
            // btn_Query
            // 
            btn_Query.Location = new System.Drawing.Point(12, 12);
            btn_Query.Name = "btn_Query";
            btn_Query.Size = new System.Drawing.Size(75, 23);
            btn_Query.TabIndex = 0;
            btn_Query.Text = "查询";
            btn_Query.UseVisualStyleBackColor = true;
            btn_Query.Click += btn_Query_Click;
            // 
            // dataGridView
            // 
            dataGridView.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView.Dock = System.Windows.Forms.DockStyle.Fill;
            dataGridView.Location = new System.Drawing.Point(0, 46);
            dataGridView.MultiSelect = false;
            dataGridView.Name = "dataGridView";
            dataGridView.ReadOnly = true;
            dataGridView.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            dataGridView.Size = new System.Drawing.Size(579, 291);
            dataGridView.TabIndex = 1;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // UclQuestion
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(dataGridView);
            Controls.Add(pal_Top);
            Name = "UclQuestion";
            Size = new System.Drawing.Size(579, 337);
            pal_Top.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel pal_Top;
        private System.Windows.Forms.DataGridView dataGridView;
        private System.Windows.Forms.Button btn_Query;
    }
}
