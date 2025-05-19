using System.Drawing;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls
{
    partial class UclMistake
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
            pal_Top = new Panel();
            btn_Delete = new Button();
            cbx_Archived = new CheckBox();
            btn_Function = new Button();
            btn_More = new Button();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            pal_Top.SuspendLayout();
            SuspendLayout();
            // 
            // dataGridView
            // 
            dataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView.Dock = DockStyle.Fill;
            dataGridView.Location = new Point(0, 46);
            dataGridView.MultiSelect = false;
            dataGridView.Name = "dataGridView";
            dataGridView.ReadOnly = true;
            dataGridView.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView.Size = new Size(693, 376);
            dataGridView.TabIndex = 0;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(btn_Delete);
            pal_Top.Controls.Add(cbx_Archived);
            pal_Top.Controls.Add(btn_Function);
            pal_Top.Controls.Add(btn_More);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(693, 46);
            pal_Top.TabIndex = 1;
            // 
            // btn_Delete
            // 
            btn_Delete.Location = new Point(174, 12);
            btn_Delete.Name = "btn_Delete";
            btn_Delete.Size = new Size(75, 23);
            btn_Delete.TabIndex = 3;
            btn_Delete.Text = "删除";
            btn_Delete.UseVisualStyleBackColor = true;
            btn_Delete.Click += btn_Delete_Click;
            // 
            // cbx_Archived
            // 
            cbx_Archived.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cbx_Archived.AutoSize = true;
            cbx_Archived.Location = new Point(605, 14);
            cbx_Archived.Name = "cbx_Archived";
            cbx_Archived.Size = new Size(75, 21);
            cbx_Archived.TabIndex = 2;
            cbx_Archived.Text = "已入题库";
            cbx_Archived.UseVisualStyleBackColor = true;
            cbx_Archived.CheckedChanged += cbx_Archived_CheckedChanged;
            // 
            // btn_Function
            // 
            btn_Function.Location = new Point(93, 12);
            btn_Function.Name = "btn_Function";
            btn_Function.Size = new Size(75, 23);
            btn_Function.TabIndex = 1;
            btn_Function.Text = "Function";
            btn_Function.UseVisualStyleBackColor = true;
            btn_Function.Click += btn_Function_Click;
            // 
            // btn_More
            // 
            btn_More.Location = new Point(12, 12);
            btn_More.Name = "btn_More";
            btn_More.Size = new Size(75, 23);
            btn_More.TabIndex = 0;
            btn_More.Text = "更多错题";
            btn_More.UseVisualStyleBackColor = true;
            btn_More.Click += btn_More_Click;
            // 
            // UclMistake
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(dataGridView);
            Controls.Add(pal_Top);
            Name = "UclMistake";
            Size = new Size(693, 422);
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            pal_Top.ResumeLayout(false);
            pal_Top.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dataGridView;
        private Panel pal_Top;
        private Button btn_More;
        private Button btn_Function;
        private CheckBox cbx_Archived;
        private Button btn_Delete;
    }
}
