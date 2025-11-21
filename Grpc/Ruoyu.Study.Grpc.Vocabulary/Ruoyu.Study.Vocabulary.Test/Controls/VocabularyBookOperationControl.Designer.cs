namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class VocabularyBookOperationControl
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
            tableLayoutPanel = new System.Windows.Forms.TableLayoutPanel();
            panelButtons = new System.Windows.Forms.TableLayoutPanel();
            btnGetAllBooks = new System.Windows.Forms.Button();
            btnGetBook = new System.Windows.Forms.Button();
            btnSearchBooks = new System.Windows.Forms.Button();
            btnAddBook = new System.Windows.Forms.Button();
            btnUpdateBook = new System.Windows.Forms.Button();
            tableLayoutPanelSearch = new System.Windows.Forms.TableLayoutPanel();
            label1 = new System.Windows.Forms.Label();
            txtBookSearchKeyword = new System.Windows.Forms.TextBox();
            label2 = new System.Windows.Forms.Label();
            nudBookSearchPage = new System.Windows.Forms.NumericUpDown();
            label3 = new System.Windows.Forms.Label();
            nudBookSearchSize = new System.Windows.Forms.NumericUpDown();
            tableLayoutPanelGetBook = new System.Windows.Forms.TableLayoutPanel();
            label4 = new System.Windows.Forms.Label();
            txtBookIdForGet = new System.Windows.Forms.TextBox();
            tableLayoutPanel.SuspendLayout();
            panelButtons.SuspendLayout();
            tableLayoutPanelSearch.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchPage).BeginInit();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchSize).BeginInit();
            tableLayoutPanelGetBook.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel
            // 
            tableLayoutPanel.ColumnCount = 1;
            tableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel.Controls.Add(panelButtons, 0, 0);
            tableLayoutPanel.Controls.Add(tableLayoutPanelSearch, 0, 1);
            tableLayoutPanel.Controls.Add(tableLayoutPanelGetBook, 0, 2);
            tableLayoutPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel.Location = new System.Drawing.Point(0, 0);
            tableLayoutPanel.Name = "tableLayoutPanel";
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 60F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            tableLayoutPanel.Size = new System.Drawing.Size(622, 140);
            tableLayoutPanel.TabIndex = 0;
            // 
            // panelButtons
            // 
            panelButtons.ColumnCount = 5;
            panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            panelButtons.Controls.Add(btnGetAllBooks, 0, 0);
            panelButtons.Controls.Add(btnGetBook, 1, 0);
            panelButtons.Controls.Add(btnSearchBooks, 2, 0);
            panelButtons.Controls.Add(btnAddBook, 3, 0);
            panelButtons.Controls.Add(btnUpdateBook, 4, 0);
            panelButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            panelButtons.Location = new System.Drawing.Point(3, 3);
            panelButtons.Name = "panelButtons";
            panelButtons.RowCount = 1;
            panelButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            panelButtons.Size = new System.Drawing.Size(616, 54);
            panelButtons.TabIndex = 0;
            // 
            // btnGetAllBooks
            // 
            btnGetAllBooks.Dock = System.Windows.Forms.DockStyle.Fill;
            btnGetAllBooks.Location = new System.Drawing.Point(3, 3);
            btnGetAllBooks.Name = "btnGetAllBooks";
            btnGetAllBooks.Size = new System.Drawing.Size(117, 48);
            btnGetAllBooks.TabIndex = 0;
            btnGetAllBooks.Text = "获取所有单词本";
            btnGetAllBooks.UseVisualStyleBackColor = true;
            btnGetAllBooks.Click += btnGetAllBooks_Click;
            // 
            // btnGetBook
            // 
            btnGetBook.Dock = System.Windows.Forms.DockStyle.Fill;
            btnGetBook.Location = new System.Drawing.Point(126, 3);
            btnGetBook.Name = "btnGetBook";
            btnGetBook.Size = new System.Drawing.Size(117, 48);
            btnGetBook.TabIndex = 1;
            btnGetBook.Text = "获取单词本";
            btnGetBook.UseVisualStyleBackColor = true;
            btnGetBook.Click += btnGetBook_Click;
            // 
            // btnSearchBooks
            // 
            btnSearchBooks.Dock = System.Windows.Forms.DockStyle.Fill;
            btnSearchBooks.Location = new System.Drawing.Point(249, 3);
            btnSearchBooks.Name = "btnSearchBooks";
            btnSearchBooks.Size = new System.Drawing.Size(117, 48);
            btnSearchBooks.TabIndex = 2;
            btnSearchBooks.Text = "搜索单词本";
            btnSearchBooks.UseVisualStyleBackColor = true;
            btnSearchBooks.Click += btnSearchBooks_Click;
            // 
            // btnAddBook
            // 
            btnAddBook.Dock = System.Windows.Forms.DockStyle.Fill;
            btnAddBook.Location = new System.Drawing.Point(372, 3);
            btnAddBook.Name = "btnAddBook";
            btnAddBook.Size = new System.Drawing.Size(117, 48);
            btnAddBook.TabIndex = 3;
            btnAddBook.Text = "添加单词本";
            btnAddBook.UseVisualStyleBackColor = true;
            btnAddBook.Click += btnAddBook_Click;
            // 
            // btnUpdateBook
            // 
            btnUpdateBook.Dock = System.Windows.Forms.DockStyle.Fill;
            btnUpdateBook.Location = new System.Drawing.Point(495, 3);
            btnUpdateBook.Name = "btnUpdateBook";
            btnUpdateBook.Size = new System.Drawing.Size(118, 48);
            btnUpdateBook.TabIndex = 4;
            btnUpdateBook.Text = "更新单词本";
            btnUpdateBook.UseVisualStyleBackColor = true;
            btnUpdateBook.Click += btnUpdateBook_Click;
            // 
            // tableLayoutPanelSearch
            // 
            tableLayoutPanelSearch.ColumnCount = 6;
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 70F));
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 60F));
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            tableLayoutPanelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 60F));
            tableLayoutPanelSearch.Controls.Add(label1, 0, 0);
            tableLayoutPanelSearch.Controls.Add(txtBookSearchKeyword, 1, 0);
            tableLayoutPanelSearch.Controls.Add(label2, 2, 0);
            tableLayoutPanelSearch.Controls.Add(nudBookSearchPage, 3, 0);
            tableLayoutPanelSearch.Controls.Add(label3, 4, 0);
            tableLayoutPanelSearch.Controls.Add(nudBookSearchSize, 5, 0);
            tableLayoutPanelSearch.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanelSearch.Location = new System.Drawing.Point(3, 63);
            tableLayoutPanelSearch.Name = "tableLayoutPanelSearch";
            tableLayoutPanelSearch.RowCount = 1;
            tableLayoutPanelSearch.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanelSearch.Size = new System.Drawing.Size(616, 34);
            tableLayoutPanelSearch.TabIndex = 1;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Dock = System.Windows.Forms.DockStyle.Fill;
            label1.Location = new System.Drawing.Point(3, 0);
            label1.Name = "label1";
            label1.Size = new System.Drawing.Size(64, 34);
            label1.TabIndex = 0;
            label1.Text = "关键词:";
            label1.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtBookSearchKeyword
            // 
            txtBookSearchKeyword.Dock = System.Windows.Forms.DockStyle.Fill;
            txtBookSearchKeyword.Location = new System.Drawing.Point(73, 3);
            txtBookSearchKeyword.Name = "txtBookSearchKeyword";
            txtBookSearchKeyword.Size = new System.Drawing.Size(336, 27);
            txtBookSearchKeyword.TabIndex = 1;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Dock = System.Windows.Forms.DockStyle.Fill;
            label2.Location = new System.Drawing.Point(415, 0);
            label2.Name = "label2";
            label2.Size = new System.Drawing.Size(34, 34);
            label2.TabIndex = 2;
            label2.Text = "页:";
            label2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // nudBookSearchPage
            // 
            nudBookSearchPage.Dock = System.Windows.Forms.DockStyle.Fill;
            nudBookSearchPage.Location = new System.Drawing.Point(455, 3);
            nudBookSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchPage.Name = "nudBookSearchPage";
            nudBookSearchPage.Size = new System.Drawing.Size(54, 27);
            nudBookSearchPage.TabIndex = 3;
            nudBookSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Dock = System.Windows.Forms.DockStyle.Fill;
            label3.Location = new System.Drawing.Point(515, 0);
            label3.Name = "label3";
            label3.Size = new System.Drawing.Size(34, 34);
            label3.TabIndex = 4;
            label3.Text = "大小:";
            label3.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // nudBookSearchSize
            // 
            nudBookSearchSize.Dock = System.Windows.Forms.DockStyle.Fill;
            nudBookSearchSize.Location = new System.Drawing.Point(555, 3);
            nudBookSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchSize.Name = "nudBookSearchSize";
            nudBookSearchSize.Size = new System.Drawing.Size(58, 27);
            nudBookSearchSize.TabIndex = 5;
            nudBookSearchSize.Value = new decimal(new int[] { 10, 0, 0, 0 });
            // 
            // tableLayoutPanelGetBook
            // 
            tableLayoutPanelGetBook.ColumnCount = 2;
            tableLayoutPanelGetBook.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 70F));
            tableLayoutPanelGetBook.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanelGetBook.Controls.Add(label4, 0, 0);
            tableLayoutPanelGetBook.Controls.Add(txtBookIdForGet, 1, 0);
            tableLayoutPanelGetBook.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanelGetBook.Location = new System.Drawing.Point(3, 103);
            tableLayoutPanelGetBook.Name = "tableLayoutPanelGetBook";
            tableLayoutPanelGetBook.RowCount = 1;
            tableLayoutPanelGetBook.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanelGetBook.Size = new System.Drawing.Size(616, 34);
            tableLayoutPanelGetBook.TabIndex = 2;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Dock = System.Windows.Forms.DockStyle.Fill;
            label4.Location = new System.Drawing.Point(3, 0);
            label4.Name = "label4";
            label4.Size = new System.Drawing.Size(64, 34);
            label4.TabIndex = 0;
            label4.Text = "单词本ID:";
            label4.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtBookIdForGet
            // 
            txtBookIdForGet.Dock = System.Windows.Forms.DockStyle.Fill;
            txtBookIdForGet.Location = new System.Drawing.Point(73, 3);
            txtBookIdForGet.Name = "txtBookIdForGet";
            txtBookIdForGet.Size = new System.Drawing.Size(540, 27);
            txtBookIdForGet.TabIndex = 1;
            // 
            // VocabularyBookOperationControl
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(9F, 20F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel);
            Name = "VocabularyBookOperationControl";
            Size = new System.Drawing.Size(622, 140);
            tableLayoutPanel.ResumeLayout(false);
            panelButtons.ResumeLayout(false);
            tableLayoutPanelSearch.ResumeLayout(false);
            tableLayoutPanelSearch.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchPage).EndInit();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchSize).EndInit();
            tableLayoutPanelGetBook.ResumeLayout(false);
            tableLayoutPanelGetBook.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel;
        private System.Windows.Forms.TableLayoutPanel panelButtons;
        private System.Windows.Forms.Button btnGetAllBooks;
        private System.Windows.Forms.Button btnGetBook;
        private System.Windows.Forms.Button btnSearchBooks;
        private System.Windows.Forms.Button btnAddBook;
        private System.Windows.Forms.Button btnUpdateBook;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanelSearch;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox txtBookSearchKeyword;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.NumericUpDown nudBookSearchPage;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.NumericUpDown nudBookSearchSize;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanelGetBook;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox txtBookIdForGet;
    }
}