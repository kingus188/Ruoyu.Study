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
            tableLayoutPanel = new TableLayoutPanel();
            panelButtons = new TableLayoutPanel();
            btnGetAllBooks = new Button();
            btnGetBook = new Button();
            btnSearchBooks = new Button();
            btnAddBook = new Button();
            btnUpdateBook = new Button();
            tableLayoutPanelSearch = new TableLayoutPanel();
            label1 = new Label();
            txtBookSearchKeyword = new TextBox();
            label2 = new Label();
            nudBookSearchPage = new NumericUpDown();
            label3 = new Label();
            nudBookSearchSize = new NumericUpDown();
            tableLayoutPanelGetBook = new TableLayoutPanel();
            label4 = new Label();
            txtBookIdForGet = new TextBox();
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
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel.Controls.Add(panelButtons, 0, 0);
            tableLayoutPanel.Controls.Add(tableLayoutPanelSearch, 0, 1);
            tableLayoutPanel.Controls.Add(tableLayoutPanelGetBook, 0, 2);
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.Location = new Point(0, 0);
            tableLayoutPanel.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanel.Name = "tableLayoutPanel";
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 51F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.Size = new Size(484, 119);
            tableLayoutPanel.TabIndex = 0;
            // 
            // panelButtons
            // 
            panelButtons.ColumnCount = 5;
            panelButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            panelButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            panelButtons.Controls.Add(btnGetAllBooks, 0, 0);
            panelButtons.Controls.Add(btnGetBook, 1, 0);
            panelButtons.Controls.Add(btnSearchBooks, 2, 0);
            panelButtons.Controls.Add(btnAddBook, 3, 0);
            panelButtons.Controls.Add(btnUpdateBook, 4, 0);
            panelButtons.Dock = DockStyle.Fill;
            panelButtons.Location = new Point(2, 3);
            panelButtons.Margin = new Padding(2, 3, 2, 3);
            panelButtons.Name = "panelButtons";
            panelButtons.RowCount = 1;
            panelButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelButtons.Size = new Size(480, 45);
            panelButtons.TabIndex = 0;
            // 
            // btnGetAllBooks
            // 
            btnGetAllBooks.Dock = DockStyle.Fill;
            btnGetAllBooks.Location = new Point(2, 3);
            btnGetAllBooks.Margin = new Padding(2, 3, 2, 3);
            btnGetAllBooks.Name = "btnGetAllBooks";
            btnGetAllBooks.Size = new Size(92, 39);
            btnGetAllBooks.TabIndex = 0;
            btnGetAllBooks.Text = "获取所有单词本";
            btnGetAllBooks.UseVisualStyleBackColor = true;
            btnGetAllBooks.Click += btnGetAllBooks_Click;
            // 
            // btnGetBook
            // 
            btnGetBook.Dock = DockStyle.Fill;
            btnGetBook.Location = new Point(98, 3);
            btnGetBook.Margin = new Padding(2, 3, 2, 3);
            btnGetBook.Name = "btnGetBook";
            btnGetBook.Size = new Size(92, 39);
            btnGetBook.TabIndex = 1;
            btnGetBook.Text = "获取单词本";
            btnGetBook.UseVisualStyleBackColor = true;
            btnGetBook.Click += btnGetBook_Click;
            // 
            // btnSearchBooks
            // 
            btnSearchBooks.Dock = DockStyle.Fill;
            btnSearchBooks.Location = new Point(194, 3);
            btnSearchBooks.Margin = new Padding(2, 3, 2, 3);
            btnSearchBooks.Name = "btnSearchBooks";
            btnSearchBooks.Size = new Size(92, 39);
            btnSearchBooks.TabIndex = 2;
            btnSearchBooks.Text = "搜索单词本";
            btnSearchBooks.UseVisualStyleBackColor = true;
            btnSearchBooks.Click += btnSearchBooks_Click;
            // 
            // btnAddBook
            // 
            btnAddBook.Dock = DockStyle.Fill;
            btnAddBook.Location = new Point(290, 3);
            btnAddBook.Margin = new Padding(2, 3, 2, 3);
            btnAddBook.Name = "btnAddBook";
            btnAddBook.Size = new Size(92, 39);
            btnAddBook.TabIndex = 3;
            btnAddBook.Text = "添加单词本";
            btnAddBook.UseVisualStyleBackColor = true;
            btnAddBook.Click += btnAddBook_Click;
            // 
            // btnUpdateBook
            // 
            btnUpdateBook.Dock = DockStyle.Fill;
            btnUpdateBook.Location = new Point(386, 3);
            btnUpdateBook.Margin = new Padding(2, 3, 2, 3);
            btnUpdateBook.Name = "btnUpdateBook";
            btnUpdateBook.Size = new Size(92, 39);
            btnUpdateBook.TabIndex = 4;
            btnUpdateBook.Text = "更新单词本";
            btnUpdateBook.UseVisualStyleBackColor = true;
            btnUpdateBook.Click += btnUpdateBook_Click;
            // 
            // tableLayoutPanelSearch
            // 
            tableLayoutPanelSearch.ColumnCount = 6;
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 31F));
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 47F));
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 31F));
            tableLayoutPanelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 47F));
            tableLayoutPanelSearch.Controls.Add(label1, 0, 0);
            tableLayoutPanelSearch.Controls.Add(txtBookSearchKeyword, 1, 0);
            tableLayoutPanelSearch.Controls.Add(label2, 2, 0);
            tableLayoutPanelSearch.Controls.Add(nudBookSearchPage, 3, 0);
            tableLayoutPanelSearch.Controls.Add(label3, 4, 0);
            tableLayoutPanelSearch.Controls.Add(nudBookSearchSize, 5, 0);
            tableLayoutPanelSearch.Dock = DockStyle.Fill;
            tableLayoutPanelSearch.Location = new Point(2, 54);
            tableLayoutPanelSearch.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanelSearch.Name = "tableLayoutPanelSearch";
            tableLayoutPanelSearch.RowCount = 1;
            tableLayoutPanelSearch.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanelSearch.Size = new Size(480, 28);
            tableLayoutPanelSearch.TabIndex = 1;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Dock = DockStyle.Fill;
            label1.Location = new Point(2, 0);
            label1.Margin = new Padding(2, 0, 2, 0);
            label1.Name = "label1";
            label1.Size = new Size(50, 28);
            label1.TabIndex = 0;
            label1.Text = "关键词:";
            label1.TextAlign = ContentAlignment.MiddleRight;
            // 
            // txtBookSearchKeyword
            // 
            txtBookSearchKeyword.Dock = DockStyle.Fill;
            txtBookSearchKeyword.Location = new Point(56, 3);
            txtBookSearchKeyword.Margin = new Padding(2, 3, 2, 3);
            txtBookSearchKeyword.Name = "txtBookSearchKeyword";
            txtBookSearchKeyword.Size = new Size(266, 23);
            txtBookSearchKeyword.TabIndex = 1;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Dock = DockStyle.Fill;
            label2.Location = new Point(326, 0);
            label2.Margin = new Padding(2, 0, 2, 0);
            label2.Name = "label2";
            label2.Size = new Size(27, 28);
            label2.TabIndex = 2;
            label2.Text = "页:";
            label2.TextAlign = ContentAlignment.MiddleRight;
            // 
            // nudBookSearchPage
            // 
            nudBookSearchPage.Dock = DockStyle.Fill;
            nudBookSearchPage.Location = new Point(357, 3);
            nudBookSearchPage.Margin = new Padding(2, 3, 2, 3);
            nudBookSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchPage.Name = "nudBookSearchPage";
            nudBookSearchPage.Size = new Size(43, 23);
            nudBookSearchPage.TabIndex = 3;
            nudBookSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Dock = DockStyle.Fill;
            label3.Location = new Point(404, 0);
            label3.Margin = new Padding(2, 0, 2, 0);
            label3.Name = "label3";
            label3.Size = new Size(27, 28);
            label3.TabIndex = 4;
            label3.Text = "大小:";
            label3.TextAlign = ContentAlignment.MiddleRight;
            // 
            // nudBookSearchSize
            // 
            nudBookSearchSize.Dock = DockStyle.Fill;
            nudBookSearchSize.Location = new Point(435, 3);
            nudBookSearchSize.Margin = new Padding(2, 3, 2, 3);
            nudBookSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchSize.Name = "nudBookSearchSize";
            nudBookSearchSize.Size = new Size(43, 23);
            nudBookSearchSize.TabIndex = 5;
            nudBookSearchSize.Value = new decimal(new int[] { 10, 0, 0, 0 });
            // 
            // tableLayoutPanelGetBook
            // 
            tableLayoutPanelGetBook.ColumnCount = 2;
            tableLayoutPanelGetBook.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
            tableLayoutPanelGetBook.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanelGetBook.Controls.Add(label4, 0, 0);
            tableLayoutPanelGetBook.Controls.Add(txtBookIdForGet, 1, 0);
            tableLayoutPanelGetBook.Dock = DockStyle.Fill;
            tableLayoutPanelGetBook.Location = new Point(2, 88);
            tableLayoutPanelGetBook.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanelGetBook.Name = "tableLayoutPanelGetBook";
            tableLayoutPanelGetBook.RowCount = 1;
            tableLayoutPanelGetBook.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanelGetBook.Size = new Size(480, 28);
            tableLayoutPanelGetBook.TabIndex = 2;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Dock = DockStyle.Fill;
            label4.Location = new Point(2, 0);
            label4.Margin = new Padding(2, 0, 2, 0);
            label4.Name = "label4";
            label4.Size = new Size(50, 28);
            label4.TabIndex = 0;
            label4.Text = "单词本ID:";
            label4.TextAlign = ContentAlignment.MiddleRight;
            // 
            // txtBookIdForGet
            // 
            txtBookIdForGet.Dock = DockStyle.Fill;
            txtBookIdForGet.Location = new Point(56, 3);
            txtBookIdForGet.Margin = new Padding(2, 3, 2, 3);
            txtBookIdForGet.Name = "txtBookIdForGet";
            txtBookIdForGet.Size = new Size(422, 23);
            txtBookIdForGet.TabIndex = 1;
            // 
            // VocabularyBookOperationControl
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel);
            Margin = new Padding(2, 3, 2, 3);
            Name = "VocabularyBookOperationControl";
            Size = new Size(484, 119);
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