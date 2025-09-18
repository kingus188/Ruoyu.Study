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
            btnKnowledgeTags = new System.Windows.Forms.Button();
            btnKnowledgeSearch = new System.Windows.Forms.Button();
            txtKnowledgeSearch = new System.Windows.Forms.TextBox();
            btn_Function = new System.Windows.Forms.Button();
            btn_New = new System.Windows.Forms.Button();
            btn_Query = new System.Windows.Forms.Button();
            dataGridView = new System.Windows.Forms.DataGridView();
            pal_Bottom = new System.Windows.Forms.Panel();
            pal_Page = new System.Windows.Forms.Panel();
            lbl_Total = new System.Windows.Forms.Label();
            lbl_Current = new System.Windows.Forms.Label();
            btn_Pre = new System.Windows.Forms.Button();
            btn_Next = new System.Windows.Forms.Button();
            pal_Top.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView).BeginInit();
            pal_Bottom.SuspendLayout();
            pal_Page.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(btnKnowledgeTags);
            pal_Top.Controls.Add(btnKnowledgeSearch);
            pal_Top.Controls.Add(txtKnowledgeSearch);
            pal_Top.Controls.Add(btn_Function);
            pal_Top.Controls.Add(btn_New);
            pal_Top.Controls.Add(btn_Query);
            pal_Top.Dock = System.Windows.Forms.DockStyle.Top;
            pal_Top.Location = new System.Drawing.Point(0, 0);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new System.Drawing.Size(658, 46);
            pal_Top.TabIndex = 0;
            // 
            // btnKnowledgeTags
            // 
            btnKnowledgeTags.Location = new System.Drawing.Point(420, 12);
            btnKnowledgeTags.Name = "btnKnowledgeTags";
            btnKnowledgeTags.Size = new System.Drawing.Size(82, 23);
            btnKnowledgeTags.TabIndex = 5;
            btnKnowledgeTags.Text = "知识点标签";
            btnKnowledgeTags.UseVisualStyleBackColor = true;
            btnKnowledgeTags.Click += btnKnowledgeTags_Click;
            // 
            // btnKnowledgeSearch
            // 
            btnKnowledgeSearch.Location = new System.Drawing.Point(329, 12);
            btnKnowledgeSearch.Name = "btnKnowledgeSearch";
            btnKnowledgeSearch.Size = new System.Drawing.Size(85, 23);
            btnKnowledgeSearch.TabIndex = 4;
            btnKnowledgeSearch.Text = "按知识点查询";
            btnKnowledgeSearch.UseVisualStyleBackColor = true;
            btnKnowledgeSearch.Click += btnKnowledgeSearch_Click;
            // 
            // txtKnowledgeSearch
            // 
            txtKnowledgeSearch.Location = new System.Drawing.Point(173, 12);
            txtKnowledgeSearch.Name = "txtKnowledgeSearch";
            txtKnowledgeSearch.PlaceholderText = "搜索知识点...";
            txtKnowledgeSearch.Size = new System.Drawing.Size(150, 23);
            txtKnowledgeSearch.TabIndex = 3;
            txtKnowledgeSearch.KeyPress += txtKnowledgeSearch_KeyPress;
            // 
            // btn_Function
            // 
            btn_Function.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btn_Function.Location = new System.Drawing.Point(574, 12);
            btn_Function.Name = "btn_Function";
            btn_Function.Size = new System.Drawing.Size(75, 23);
            btn_Function.TabIndex = 2;
            btn_Function.Text = "Function";
            btn_Function.UseVisualStyleBackColor = true;
            btn_Function.Click += btn_Function_Click;
            // 
            // btn_New
            // 
            btn_New.Location = new System.Drawing.Point(93, 12);
            btn_New.Name = "btn_New";
            btn_New.Size = new System.Drawing.Size(75, 23);
            btn_New.TabIndex = 1;
            btn_New.Text = "新增";
            btn_New.UseVisualStyleBackColor = true;
            btn_New.Click += btn_New_Click;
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
            dataGridView.Size = new System.Drawing.Size(658, 245);
            dataGridView.TabIndex = 1;
            dataGridView.CellDoubleClick += dataGridView_CellDoubleClick;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(pal_Page);
            pal_Bottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            pal_Bottom.Location = new System.Drawing.Point(0, 291);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new System.Drawing.Size(658, 46);
            pal_Bottom.TabIndex = 2;
            // 
            // pal_Page
            // 
            pal_Page.Controls.Add(lbl_Total);
            pal_Page.Controls.Add(lbl_Current);
            pal_Page.Controls.Add(btn_Pre);
            pal_Page.Controls.Add(btn_Next);
            pal_Page.Dock = System.Windows.Forms.DockStyle.Right;
            pal_Page.Location = new System.Drawing.Point(349, 0);
            pal_Page.Name = "pal_Page";
            pal_Page.Size = new System.Drawing.Size(309, 46);
            pal_Page.TabIndex = 0;
            // 
            // lbl_Total
            // 
            lbl_Total.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            lbl_Total.AutoSize = true;
            lbl_Total.Location = new System.Drawing.Point(23, 15);
            lbl_Total.Name = "lbl_Total";
            lbl_Total.Size = new System.Drawing.Size(43, 17);
            lbl_Total.TabIndex = 2;
            lbl_Total.Text = "label2";
            // 
            // lbl_Current
            // 
            lbl_Current.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            lbl_Current.AutoSize = true;
            lbl_Current.Location = new System.Drawing.Point(171, 15);
            lbl_Current.Name = "lbl_Current";
            lbl_Current.Size = new System.Drawing.Size(43, 17);
            lbl_Current.TabIndex = 1;
            lbl_Current.Text = "label1";
            // 
            // btn_Pre
            // 
            btn_Pre.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btn_Pre.Location = new System.Drawing.Point(83, 12);
            btn_Pre.Name = "btn_Pre";
            btn_Pre.Size = new System.Drawing.Size(75, 23);
            btn_Pre.TabIndex = 0;
            btn_Pre.Text = "上一页";
            btn_Pre.UseVisualStyleBackColor = true;
            btn_Pre.Click += btn_Pre_Click;
            // 
            // btn_Next
            // 
            btn_Next.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btn_Next.Location = new System.Drawing.Point(225, 12);
            btn_Next.Name = "btn_Next";
            btn_Next.Size = new System.Drawing.Size(75, 23);
            btn_Next.TabIndex = 0;
            btn_Next.Text = "下一页";
            btn_Next.UseVisualStyleBackColor = true;
            btn_Next.Click += btn_Next_Click;
            // 
            // UclQuestion
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(dataGridView);
            Controls.Add(pal_Top);
            Controls.Add(pal_Bottom);
            Name = "UclQuestion";
            Size = new System.Drawing.Size(658, 337);
            pal_Top.ResumeLayout(false);
            pal_Top.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView).EndInit();
            pal_Bottom.ResumeLayout(false);
            pal_Page.ResumeLayout(false);
            pal_Page.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel pal_Top;
        private System.Windows.Forms.DataGridView dataGridView;
        private System.Windows.Forms.Button btn_Query;
        private System.Windows.Forms.Panel pal_Bottom;
        private System.Windows.Forms.Panel pal_Page;
        private System.Windows.Forms.Label lbl_Total;
        private System.Windows.Forms.Label lbl_Current;
        private System.Windows.Forms.Button btn_Pre;
        private System.Windows.Forms.Button btn_Next;
        private System.Windows.Forms.Button btn_New;
        private System.Windows.Forms.Button btn_Function;
        private System.Windows.Forms.TextBox txtKnowledgeSearch;
        private System.Windows.Forms.Button btnKnowledgeSearch;
        private System.Windows.Forms.Button btnKnowledgeTags;
    }
}
