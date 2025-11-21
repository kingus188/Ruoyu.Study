namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class VocabularyBookManager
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
            tableLayoutPanel1 = new TableLayoutPanel();
            panelButtons = new TableLayoutPanel();
            btnGetAllBooks = new Button();
            btnGetBook = new Button();
            btnSearchBooks = new Button();
            btnAddBook = new Button();
            btnUpdateBook = new Button();
            panelGetBook = new TableLayoutPanel();
            txtBookIdForGet = new TextBox();
            labelGetBookId = new Label();
            panelSearch = new TableLayoutPanel();
            labelKeyword = new Label();
            labelPage = new Label();
            labelSize = new Label();
            txtBookSearchKeyword = new TextBox();
            nudBookSearchPage = new NumericUpDown();
            nudBookSearchSize = new NumericUpDown();
            tableLayoutPanel1.SuspendLayout();
            panelButtons.SuspendLayout();
            panelGetBook.SuspendLayout();
            panelSearch.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchPage).BeginInit();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchSize).BeginInit();
            SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.Controls.Add(panelButtons, 0, 0);
            tableLayoutPanel1.Controls.Add(panelGetBook, 0, 1);
            tableLayoutPanel1.Controls.Add(panelSearch, 0, 2);
            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Location = new Point(0, 0);
            tableLayoutPanel1.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 3;
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 57F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel1.Size = new Size(622, 132);
            tableLayoutPanel1.TabIndex = 0;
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
            panelButtons.Size = new Size(618, 51);
            panelButtons.TabIndex = 0;
            // 
            // btnGetAllBooks
            // 
            btnGetAllBooks.Dock = DockStyle.Fill;
            btnGetAllBooks.Location = new Point(2, 3);
            btnGetAllBooks.Margin = new Padding(2, 3, 2, 3);
            btnGetAllBooks.Name = "btnGetAllBooks";
            btnGetAllBooks.Size = new Size(119, 45);
            btnGetAllBooks.TabIndex = 0;
            btnGetAllBooks.Text = "获取所有单词本";
            btnGetAllBooks.UseVisualStyleBackColor = true;
            btnGetAllBooks.Click += btnGetAllBooks_Click;
            // 
            // btnGetBook
            // 
            btnGetBook.Dock = DockStyle.Fill;
            btnGetBook.Location = new Point(125, 3);
            btnGetBook.Margin = new Padding(2, 3, 2, 3);
            btnGetBook.Name = "btnGetBook";
            btnGetBook.Size = new Size(119, 45);
            btnGetBook.TabIndex = 1;
            btnGetBook.Text = "获取指定单词本";
            btnGetBook.UseVisualStyleBackColor = true;
            btnGetBook.Click += btnGetBook_Click;
            // 
            // btnSearchBooks
            // 
            btnSearchBooks.Dock = DockStyle.Fill;
            btnSearchBooks.Location = new Point(248, 3);
            btnSearchBooks.Margin = new Padding(2, 3, 2, 3);
            btnSearchBooks.Name = "btnSearchBooks";
            btnSearchBooks.Size = new Size(119, 45);
            btnSearchBooks.TabIndex = 2;
            btnSearchBooks.Text = "搜索单词本";
            btnSearchBooks.UseVisualStyleBackColor = true;
            btnSearchBooks.Click += btnSearchBooks_Click;
            // 
            // btnAddBook
            // 
            btnAddBook.Dock = DockStyle.Fill;
            btnAddBook.Location = new Point(371, 3);
            btnAddBook.Margin = new Padding(2, 3, 2, 3);
            btnAddBook.Name = "btnAddBook";
            btnAddBook.Size = new Size(119, 45);
            btnAddBook.TabIndex = 3;
            btnAddBook.Text = "添加单词本";
            btnAddBook.UseVisualStyleBackColor = true;
            btnAddBook.Click += btnAddBook_Click;
            // 
            // btnUpdateBook
            // 
            btnUpdateBook.Dock = DockStyle.Fill;
            btnUpdateBook.Location = new Point(494, 3);
            btnUpdateBook.Margin = new Padding(2, 3, 2, 3);
            btnUpdateBook.Name = "btnUpdateBook";
            btnUpdateBook.Size = new Size(122, 45);
            btnUpdateBook.TabIndex = 4;
            btnUpdateBook.Text = "更新单词本";
            btnUpdateBook.UseVisualStyleBackColor = true;
            btnUpdateBook.Click += btnUpdateBook_Click;
            // 
            // panelGetBook
            // 
            panelGetBook.ColumnCount = 2;
            panelGetBook.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            panelGetBook.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panelGetBook.Controls.Add(txtBookIdForGet, 1, 0);
            panelGetBook.Controls.Add(labelGetBookId, 0, 0);
            panelGetBook.Dock = DockStyle.Fill;
            panelGetBook.Location = new Point(2, 60);
            panelGetBook.Margin = new Padding(2, 3, 2, 3);
            panelGetBook.Name = "panelGetBook";
            panelGetBook.RowCount = 1;
            panelGetBook.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelGetBook.Size = new Size(618, 32);
            panelGetBook.TabIndex = 1;
            // 
            // txtBookIdForGet
            // 
            txtBookIdForGet.Dock = DockStyle.Fill;
            txtBookIdForGet.Location = new Point(80, 3);
            txtBookIdForGet.Margin = new Padding(2, 3, 2, 3);
            txtBookIdForGet.Name = "txtBookIdForGet";
            txtBookIdForGet.Size = new Size(536, 23);
            txtBookIdForGet.TabIndex = 1;
            // 
            // labelGetBookId
            // 
            labelGetBookId.Dock = DockStyle.Fill;
            labelGetBookId.Location = new Point(2, 0);
            labelGetBookId.Margin = new Padding(2, 0, 2, 0);
            labelGetBookId.Name = "labelGetBookId";
            labelGetBookId.Size = new Size(74, 32);
            labelGetBookId.TabIndex = 0;
            labelGetBookId.Text = "单词本ID:";
            labelGetBookId.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // panelSearch
            // 
            panelSearch.ColumnCount = 6;
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39F));
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62F));
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39F));
            panelSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62F));
            panelSearch.Controls.Add(labelKeyword, 0, 0);
            panelSearch.Controls.Add(labelPage, 2, 0);
            panelSearch.Controls.Add(labelSize, 4, 0);
            panelSearch.Controls.Add(txtBookSearchKeyword, 1, 0);
            panelSearch.Controls.Add(nudBookSearchPage, 3, 0);
            panelSearch.Controls.Add(nudBookSearchSize, 5, 0);
            panelSearch.Dock = DockStyle.Fill;
            panelSearch.Location = new Point(2, 98);
            panelSearch.Margin = new Padding(2, 3, 2, 3);
            panelSearch.Name = "panelSearch";
            panelSearch.RowCount = 1;
            panelSearch.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelSearch.Size = new Size(618, 32);
            panelSearch.TabIndex = 2;
            // 
            // labelKeyword
            // 
            labelKeyword.Dock = DockStyle.Fill;
            labelKeyword.Location = new Point(2, 0);
            labelKeyword.Margin = new Padding(2, 0, 2, 0);
            labelKeyword.Name = "labelKeyword";
            labelKeyword.Size = new Size(74, 32);
            labelKeyword.TabIndex = 0;
            labelKeyword.Text = "关键字:";
            labelKeyword.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // labelPage
            // 
            labelPage.Dock = DockStyle.Fill;
            labelPage.Location = new Point(418, 0);
            labelPage.Margin = new Padding(2, 0, 2, 0);
            labelPage.Name = "labelPage";
            labelPage.Size = new Size(35, 32);
            labelPage.TabIndex = 1;
            labelPage.Text = "页码:";
            labelPage.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // labelSize
            // 
            labelSize.Dock = DockStyle.Fill;
            labelSize.Location = new Point(519, 0);
            labelSize.Margin = new Padding(2, 0, 2, 0);
            labelSize.Name = "labelSize";
            labelSize.Size = new Size(35, 32);
            labelSize.TabIndex = 2;
            labelSize.Text = "大小:";
            labelSize.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtBookSearchKeyword
            // 
            txtBookSearchKeyword.Dock = DockStyle.Fill;
            txtBookSearchKeyword.Location = new Point(80, 3);
            txtBookSearchKeyword.Margin = new Padding(2, 3, 2, 3);
            txtBookSearchKeyword.Name = "txtBookSearchKeyword";
            txtBookSearchKeyword.Size = new Size(334, 23);
            txtBookSearchKeyword.TabIndex = 3;
            // 
            // nudBookSearchPage
            // 
            nudBookSearchPage.Dock = DockStyle.Fill;
            nudBookSearchPage.Location = new Point(457, 3);
            nudBookSearchPage.Margin = new Padding(2, 3, 2, 3);
            nudBookSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchPage.Name = "nudBookSearchPage";
            nudBookSearchPage.Size = new Size(58, 23);
            nudBookSearchPage.TabIndex = 4;
            nudBookSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
            // 
            // nudBookSearchSize
            // 
            nudBookSearchSize.Dock = DockStyle.Fill;
            nudBookSearchSize.Location = new Point(558, 3);
            nudBookSearchSize.Margin = new Padding(2, 3, 2, 3);
            nudBookSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudBookSearchSize.Name = "nudBookSearchSize";
            nudBookSearchSize.Size = new Size(58, 23);
            nudBookSearchSize.TabIndex = 5;
            nudBookSearchSize.Value = new decimal(new int[] { 10, 0, 0, 0 });
            // 
            // VocabularyBookManager
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel1);
            Margin = new Padding(2, 3, 2, 3);
            Name = "VocabularyBookManager";
            Size = new Size(622, 132);
            tableLayoutPanel1.ResumeLayout(false);
            panelButtons.ResumeLayout(false);
            panelGetBook.ResumeLayout(false);
            panelGetBook.PerformLayout();
            panelSearch.ResumeLayout(false);
            panelSearch.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchPage).EndInit();
            ((System.ComponentModel.ISupportInitialize)nudBookSearchSize).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.TableLayoutPanel panelButtons;
        private System.Windows.Forms.Button btnGetAllBooks;
        private System.Windows.Forms.Button btnGetBook;
        private System.Windows.Forms.Button btnSearchBooks;
        private System.Windows.Forms.Button btnAddBook;
        private System.Windows.Forms.Button btnUpdateBook;
        private System.Windows.Forms.TableLayoutPanel panelGetBook;
        private System.Windows.Forms.Label labelGetBookId;
        private System.Windows.Forms.TextBox txtBookIdForGet;
        private System.Windows.Forms.TableLayoutPanel panelSearch;
        private System.Windows.Forms.Label labelKeyword;
        private System.Windows.Forms.Label labelPage;
        private System.Windows.Forms.Label labelSize;
        private System.Windows.Forms.TextBox txtBookSearchKeyword;
        private System.Windows.Forms.NumericUpDown nudBookSearchPage;
        private System.Windows.Forms.NumericUpDown nudBookSearchSize;
    }
}
