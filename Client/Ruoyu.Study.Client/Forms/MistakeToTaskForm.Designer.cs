namespace Ruoyu.Study.Client.Forms
{
    partial class MistakeToTaskForm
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
            pal_buttom = new Panel();
            btn_Delete = new Button();
            btn_Commit = new Button();
            dataGridView = new DataGridView();
            pal_buttom.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            SuspendLayout();
            // 
            // pal_buttom
            // 
            pal_buttom.Controls.Add(btn_Delete);
            pal_buttom.Controls.Add(btn_Commit);
            pal_buttom.Dock = DockStyle.Bottom;
            pal_buttom.Location = new Point(0, 404);
            pal_buttom.Name = "pal_buttom";
            pal_buttom.Size = new Size(705, 46);
            pal_buttom.TabIndex = 0;
            // 
            // btn_Delete
            // 
            btn_Delete.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Delete.Location = new Point(11, 10);
            btn_Delete.Margin = new Padding(2);
            btn_Delete.Name = "btn_Delete";
            btn_Delete.Size = new Size(75, 25);
            btn_Delete.TabIndex = 3;
            btn_Delete.Text = "删除所选";
            btn_Delete.UseVisualStyleBackColor = true;
            btn_Delete.Click += btn_Delete_Click;
            // 
            // btn_Commit
            // 
            btn_Commit.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Commit.Location = new Point(619, 10);
            btn_Commit.Margin = new Padding(2);
            btn_Commit.Name = "btn_Commit";
            btn_Commit.Size = new Size(75, 25);
            btn_Commit.TabIndex = 2;
            btn_Commit.Text = "创建任务";
            btn_Commit.UseVisualStyleBackColor = true;
            btn_Commit.Click += btn_Commit_Click;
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
            dataGridView.Size = new Size(705, 404);
            dataGridView.TabIndex = 1;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // MistakeToTaskForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(705, 450);
            Controls.Add(dataGridView);
            Controls.Add(pal_buttom);
            Name = "MistakeToTaskForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "已选择错题";
            pal_buttom.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_buttom;
        private DataGridView dataGridView;
        private Button btn_Delete;
        private Button btn_Commit;
    }
}