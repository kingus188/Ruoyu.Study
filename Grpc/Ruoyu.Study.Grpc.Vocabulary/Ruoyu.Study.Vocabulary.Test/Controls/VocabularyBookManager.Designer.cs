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
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.panelButtons = new System.Windows.Forms.TableLayoutPanel();
            this.btnGetAllBooks = new System.Windows.Forms.Button();
            this.btnGetBook = new System.Windows.Forms.Button();
            this.btnSearchBooks = new System.Windows.Forms.Button();
            this.btnAddBook = new System.Windows.Forms.Button();
            this.btnUpdateBook = new System.Windows.Forms.Button();
            this.panelGetBook = new System.Windows.Forms.TableLayoutPanel();
            this.txtBookIdForGet = new System.Windows.Forms.TextBox();
            this.labelGetBookId = new System.Windows.Forms.Label();
            this.panelSearch = new System.Windows.Forms.TableLayoutPanel();
            this.labelKeyword = new System.Windows.Forms.Label();
            this.labelPage = new System.Windows.Forms.Label();
            this.labelSize = new System.Windows.Forms.Label();
            this.txtBookSearchKeyword = new System.Windows.Forms.TextBox();
            this.nudBookSearchPage = new System.Windows.Forms.NumericUpDown();
            this.nudBookSearchSize = new System.Windows.Forms.NumericUpDown();
            this.tableLayoutPanel1.SuspendLayout();
            this.panelButtons.SuspendLayout();
            this.panelGetBook.SuspendLayout();
            this.panelSearch.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.nudBookSearchPage)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.nudBookSearchSize)).BeginInit();
            this.SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.ColumnCount = 1;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel1.Controls.Add(this.panelButtons, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.panelGetBook, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.panelSearch, 0, 2);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 0);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 3;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 60F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 40F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(800, 140);
            this.tableLayoutPanel1.TabIndex = 0;
            // 
            // panelButtons
            // 
            this.panelButtons.ColumnCount = 5;
            this.panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.panelButtons.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.panelButtons.Controls.Add(this.btnGetAllBooks, 0, 0);
            this.panelButtons.Controls.Add(this.btnGetBook, 1, 0);
            this.panelButtons.Controls.Add(this.btnSearchBooks, 2, 0);
            this.panelButtons.Controls.Add(this.btnAddBook, 3, 0);
            this.panelButtons.Controls.Add(this.btnUpdateBook, 4, 0);
            this.panelButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelButtons.Location = new System.Drawing.Point(3, 3);
            this.panelButtons.Name = "panelButtons";
            this.panelButtons.RowCount = 1;
            this.panelButtons.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.panelButtons.Size = new System.Drawing.Size(794, 54);
            this.panelButtons.TabIndex = 0;
            // 
            // btnGetAllBooks
            // 
            this.btnGetAllBooks.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnGetAllBooks.Location = new System.Drawing.Point(3, 3);
            this.btnGetAllBooks.Name = "btnGetAllBooks";
            this.btnGetAllBooks.Size = new System.Drawing.Size(256, 48);
            this.btnGetAllBooks.TabIndex = 0;
            this.btnGetAllBooks.Text = "获取所有单词本";
            this.btnGetAllBooks.UseVisualStyleBackColor = true;
            this.btnGetAllBooks.Click += new System.EventHandler(this.btnGetAllBooks_Click);
            // 
            // btnGetBook
            // 
            this.btnGetBook.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnGetBook.Location = new System.Drawing.Point(265, 3);
            this.btnGetBook.Name = "btnGetBook";
            this.btnGetBook.Size = new System.Drawing.Size(256, 48);
            this.btnGetBook.TabIndex = 1;
            this.btnGetBook.Text = "获取指定单词本";
            this.btnGetBook.UseVisualStyleBackColor = true;
            this.btnGetBook.Click += new System.EventHandler(this.btnGetBook_Click);
            // 
            // btnSearchBooks
            // 
            this.btnSearchBooks.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnSearchBooks.Location = new System.Drawing.Point(319, 3);
            this.btnSearchBooks.Name = "btnSearchBooks";
            this.btnSearchBooks.Size = new System.Drawing.Size(152, 48);
            this.btnSearchBooks.TabIndex = 2;
            this.btnSearchBooks.Text = "搜索单词本";
            this.btnSearchBooks.UseVisualStyleBackColor = true;
            this.btnSearchBooks.Click += new System.EventHandler(this.btnSearchBooks_Click);
            // 
            // btnAddBook
            // 
            this.btnAddBook.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnAddBook.Location = new System.Drawing.Point(477, 3);
            this.btnAddBook.Name = "btnAddBook";
            this.btnAddBook.Size = new System.Drawing.Size(152, 48);
            this.btnAddBook.TabIndex = 3;
            this.btnAddBook.Text = "添加单词本";
            this.btnAddBook.UseVisualStyleBackColor = true;
            this.btnAddBook.Click += new System.EventHandler(this.btnAddBook_Click);
            // 
            // btnUpdateBook
            // 
            this.btnUpdateBook.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnUpdateBook.Location = new System.Drawing.Point(635, 3);
            this.btnUpdateBook.Name = "btnUpdateBook";
            this.btnUpdateBook.Size = new System.Drawing.Size(156, 48);
            this.btnUpdateBook.TabIndex = 4;
            this.btnUpdateBook.Text = "更新单词本";
            this.btnUpdateBook.UseVisualStyleBackColor = true;
            this.btnUpdateBook.Click += new System.EventHandler(this.btnUpdateBook_Click);
            // 
            // panelGetBook
            // 
            this.panelGetBook.ColumnCount = 2;
            this.panelGetBook.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 100F));
            this.panelGetBook.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.panelGetBook.Controls.Add(this.txtBookIdForGet, 1, 0);
            this.panelGetBook.Controls.Add(this.labelGetBookId, 0, 0);
            this.panelGetBook.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelGetBook.Location = new System.Drawing.Point(3, 63);
            this.panelGetBook.Name = "panelGetBook";
            this.panelGetBook.RowCount = 1;
            this.panelGetBook.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.panelGetBook.Size = new System.Drawing.Size(794, 34);
            this.panelGetBook.TabIndex = 1;
            // 
            // txtBookIdForGet
            // 
            this.txtBookIdForGet.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtBookIdForGet.Location = new System.Drawing.Point(103, 3);
            this.txtBookIdForGet.Name = "txtBookIdForGet";
            this.txtBookIdForGet.Size = new System.Drawing.Size(688, 26);
            this.txtBookIdForGet.TabIndex = 1;
            // 
            // labelGetBookId
            // 
            this.labelGetBookId.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelGetBookId.Location = new System.Drawing.Point(3, 0);
            this.labelGetBookId.Name = "labelGetBookId";
            this.labelGetBookId.Size = new System.Drawing.Size(94, 34);
            this.labelGetBookId.TabIndex = 0;
            this.labelGetBookId.Text = "单词本ID:";
            this.labelGetBookId.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // panelSearch
            // 
            this.panelSearch.ColumnCount = 6;
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 100F));
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 50F));
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 80F));
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 50F));
            this.panelSearch.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 80F));
            this.panelSearch.Controls.Add(this.labelKeyword, 0, 0);
            this.panelSearch.Controls.Add(this.labelPage, 2, 0);
            this.panelSearch.Controls.Add(this.labelSize, 4, 0);
            this.panelSearch.Controls.Add(this.txtBookSearchKeyword, 1, 0);
            this.panelSearch.Controls.Add(this.nudBookSearchPage, 3, 0);
            this.panelSearch.Controls.Add(this.nudBookSearchSize, 5, 0);
            this.panelSearch.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelSearch.Location = new System.Drawing.Point(3, 103);
            this.panelSearch.Name = "panelSearch";
            this.panelSearch.RowCount = 1;
            this.panelSearch.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.panelSearch.Size = new System.Drawing.Size(794, 34);
            this.panelSearch.TabIndex = 2;
            // 
            // labelKeyword
            // 
            this.labelKeyword.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelKeyword.Location = new System.Drawing.Point(3, 0);
            this.labelKeyword.Name = "labelKeyword";
            this.labelKeyword.Size = new System.Drawing.Size(94, 34);
            this.labelKeyword.TabIndex = 0;
            this.labelKeyword.Text = "关键字:";
            this.labelKeyword.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // labelPage
            // 
            this.labelPage.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelPage.Location = new System.Drawing.Point(388, 0);
            this.labelPage.Name = "labelPage";
            this.labelPage.Size = new System.Drawing.Size(44, 34);
            this.labelPage.TabIndex = 1;
            this.labelPage.Text = "页码:";
            this.labelPage.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // labelSize
            // 
            this.labelSize.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelSize.Location = new System.Drawing.Point(478, 0);
            this.labelSize.Name = "labelSize";
            this.labelSize.Size = new System.Drawing.Size(44, 34);
            this.labelSize.TabIndex = 2;
            this.labelSize.Text = "大小:";
            this.labelSize.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // txtBookSearchKeyword
            // 
            this.txtBookSearchKeyword.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtBookSearchKeyword.Location = new System.Drawing.Point(103, 3);
            this.txtBookSearchKeyword.Name = "txtBookSearchKeyword";
            this.txtBookSearchKeyword.Size = new System.Drawing.Size(279, 26);
            this.txtBookSearchKeyword.TabIndex = 3;
            // 
            // nudBookSearchPage
            // 
            this.nudBookSearchPage.Dock = System.Windows.Forms.DockStyle.Fill;
            this.nudBookSearchPage.Location = new System.Drawing.Point(438, 3);
            this.nudBookSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.nudBookSearchPage.Name = "nudBookSearchPage";
            this.nudBookSearchPage.Size = new System.Drawing.Size(34, 26);
            this.nudBookSearchPage.TabIndex = 4;
            this.nudBookSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
            // 
            // nudBookSearchSize
            // 
            this.nudBookSearchSize.Dock = System.Windows.Forms.DockStyle.Fill;
            this.nudBookSearchSize.Location = new System.Drawing.Point(528, 3);
            this.nudBookSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.nudBookSearchSize.Name = "nudBookSearchSize";
            this.nudBookSearchSize.Size = new System.Drawing.Size(74, 26);
            this.nudBookSearchSize.TabIndex = 5;
            this.nudBookSearchSize.Value = new decimal(new int[] { 10, 0, 0, 0 });
            // 
            // VocabularyBookManager
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 18F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.tableLayoutPanel1);
            this.Name = "VocabularyBookManager";
            this.Size = new System.Drawing.Size(800, 140);
            this.tableLayoutPanel1.ResumeLayout(false);
            this.panelButtons.ResumeLayout(false);
            this.panelGetBook.ResumeLayout(false);
            this.panelGetBook.PerformLayout();
            this.panelSearch.ResumeLayout(false);
            this.panelSearch.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.nudBookSearchPage)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.nudBookSearchSize)).EndInit();
            this.ResumeLayout(false);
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
