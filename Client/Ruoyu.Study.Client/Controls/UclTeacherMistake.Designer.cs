namespace Ruoyu.Study.Client.Controls
{
    partial class UclTeacherMistake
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
            pal_buttom = new Panel();
            btn_More = new Button();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            pal_buttom.SuspendLayout();
            SuspendLayout();
            // 
            // dataGridView
            // 
            dataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView.Dock = DockStyle.Fill;
            dataGridView.Location = new Point(0, 0);
            dataGridView.Name = "dataGridView";
            dataGridView.ReadOnly = true;
            dataGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView.Size = new Size(693, 370);
            dataGridView.TabIndex = 0;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // pal_buttom
            // 
            pal_buttom.Controls.Add(btn_More);
            pal_buttom.Dock = DockStyle.Bottom;
            pal_buttom.Location = new Point(0, 370);
            pal_buttom.Name = "pal_buttom";
            pal_buttom.Size = new Size(693, 52);
            pal_buttom.TabIndex = 1;
            // 
            // btn_More
            // 
            btn_More.Location = new Point(13, 13);
            btn_More.Name = "btn_More";
            btn_More.Size = new Size(75, 23);
            btn_More.TabIndex = 0;
            btn_More.Text = "更多";
            btn_More.UseVisualStyleBackColor = true;
            btn_More.Click += btn_More_Click;
            // 
            // UclTeacherMistake
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(dataGridView);
            Controls.Add(pal_buttom);
            Name = "UclTeacherMistake";
            Size = new Size(693, 422);
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            pal_buttom.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dataGridView;
        private Panel pal_buttom;
        private Button btn_More;
    }
}
