using System.Drawing;
using System.Windows.Forms;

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
            dgv_TaskInfo = new DataGridView();
            pal_Top = new Panel();
            btn_Refresh = new Button();
            splitContainer = new SplitContainer();
            dgv_TaskItem = new DataGridView();
            btn_ShowComments = new Button();
            ((System.ComponentModel.ISupportInitialize)dgv_TaskInfo).BeginInit();
            pal_Top.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer).BeginInit();
            splitContainer.Panel1.SuspendLayout();
            splitContainer.Panel2.SuspendLayout();
            splitContainer.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgv_TaskItem).BeginInit();
            SuspendLayout();
            // 
            // dgv_TaskInfo
            // 
            dgv_TaskInfo.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgv_TaskInfo.Dock = DockStyle.Fill;
            dgv_TaskInfo.Location = new Point(0, 0);
            dgv_TaskInfo.MultiSelect = false;
            dgv_TaskInfo.Name = "dgv_TaskInfo";
            dgv_TaskInfo.ReadOnly = true;
            dgv_TaskInfo.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv_TaskInfo.Size = new Size(666, 178);
            dgv_TaskInfo.TabIndex = 0;
            dgv_TaskInfo.CellDoubleClick += dgv_TaskInfo_CellDoubleClick;
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(btn_ShowComments);
            pal_Top.Controls.Add(btn_Refresh);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(668, 46);
            pal_Top.TabIndex = 1;
            // 
            // btn_Refresh
            // 
            btn_Refresh.Location = new Point(12, 12);
            btn_Refresh.Name = "btn_Refresh";
            btn_Refresh.Size = new Size(75, 23);
            btn_Refresh.TabIndex = 0;
            btn_Refresh.Text = "刷新";
            btn_Refresh.UseVisualStyleBackColor = true;
            btn_Refresh.Click += btn_Refresh_Click;
            // 
            // splitContainer
            // 
            splitContainer.BorderStyle = BorderStyle.FixedSingle;
            splitContainer.Dock = DockStyle.Fill;
            splitContainer.Location = new Point(0, 46);
            splitContainer.Name = "splitContainer";
            splitContainer.Orientation = Orientation.Horizontal;
            // 
            // splitContainer.Panel1
            // 
            splitContainer.Panel1.Controls.Add(dgv_TaskInfo);
            // 
            // splitContainer.Panel2
            // 
            splitContainer.Panel2.Controls.Add(dgv_TaskItem);
            splitContainer.Size = new Size(668, 333);
            splitContainer.SplitterDistance = 180;
            splitContainer.TabIndex = 2;
            // 
            // dgv_TaskItem
            // 
            dgv_TaskItem.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgv_TaskItem.Dock = DockStyle.Fill;
            dgv_TaskItem.Location = new Point(0, 0);
            dgv_TaskItem.MultiSelect = false;
            dgv_TaskItem.Name = "dgv_TaskItem";
            dgv_TaskItem.ReadOnly = true;
            dgv_TaskItem.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv_TaskItem.Size = new Size(666, 147);
            dgv_TaskItem.TabIndex = 0;
            dgv_TaskItem.CellDoubleClick += dgv_TaskItem_CellDoubleClick;
            // 
            // btn_ShowComments
            // 
            btn_ShowComments.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btn_ShowComments.Location = new Point(581, 12);
            btn_ShowComments.Name = "btn_ShowComments";
            btn_ShowComments.Size = new Size(75, 23);
            btn_ShowComments.TabIndex = 1;
            btn_ShowComments.Text = "查看备注";
            btn_ShowComments.UseVisualStyleBackColor = true;
            btn_ShowComments.Click += btn_ShowComments_Click;
            // 
            // UclTask
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(splitContainer);
            Controls.Add(pal_Top);
            Name = "UclTask";
            Size = new Size(668, 379);
            ((System.ComponentModel.ISupportInitialize)dgv_TaskInfo).EndInit();
            pal_Top.ResumeLayout(false);
            splitContainer.Panel1.ResumeLayout(false);
            splitContainer.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer).EndInit();
            splitContainer.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgv_TaskItem).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DataGridView dgv_TaskInfo;
        private Panel pal_Top;
        private Button btn_Refresh;
        private SplitContainer splitContainer;
        private DataGridView dgv_TaskItem;
        private Button btn_ShowComments;
    }
}
