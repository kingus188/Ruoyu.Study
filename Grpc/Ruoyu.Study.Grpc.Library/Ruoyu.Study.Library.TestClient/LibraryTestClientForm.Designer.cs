namespace Ruoyu.Study.Library.TestClient
{
    partial class LibraryTestClientForm
    {
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;


    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
            this.tabControl1 = new System.Windows.Forms.TabControl();
            this.tabPage1 = new System.Windows.Forms.TabPage();
            this.tabPage2 = new System.Windows.Forms.TabPage();
            this.tabPage3 = new System.Windows.Forms.TabPage();
            this.lblStatus = new System.Windows.Forms.Label();
            
            // 题目管理控件
            this.grpQuestionInfo = new System.Windows.Forms.GroupBox();
            this.lblUserId = new System.Windows.Forms.Label();
            this.txtUserId = new System.Windows.Forms.TextBox();
            this.lblSubject = new System.Windows.Forms.Label();
            this.cmbSubject = new System.Windows.Forms.ComboBox();
            this.lblGrade = new System.Windows.Forms.Label();
            this.cmbGrade = new System.Windows.Forms.ComboBox();
            this.lblQuestionId = new System.Windows.Forms.Label();
            this.txtQuestionId = new System.Windows.Forms.TextBox();
            this.lblQuestionLevel = new System.Windows.Forms.Label();
            this.numQuestionLevel = new System.Windows.Forms.NumericUpDown();
            this.lblQuestionType = new System.Windows.Forms.Label();
            this.cmbQuestionType = new System.Windows.Forms.ComboBox();
            this.lblQuestionContent = new System.Windows.Forms.Label();
            this.txtQuestionContent = new System.Windows.Forms.TextBox();
            this.btnAddQuestion = new System.Windows.Forms.Button();
            this.btnGetQuestion = new System.Windows.Forms.Button();
            
            this.grpSearch = new System.Windows.Forms.GroupBox();
            this.lblSearchKeyword = new System.Windows.Forms.Label();
            this.txtSearchKeyword = new System.Windows.Forms.TextBox();
            this.lblPage = new System.Windows.Forms.Label();
            this.numPage = new System.Windows.Forms.NumericUpDown();
            this.lblSize = new System.Windows.Forms.Label();
            this.numSize = new System.Windows.Forms.NumericUpDown();
            this.btnSearchQuestions = new System.Windows.Forms.Button();
            
            this.grpResults = new System.Windows.Forms.GroupBox();
            this.lstQuestions = new System.Windows.Forms.ListBox();
            this.lblTotalCount = new System.Windows.Forms.Label();
            this.lblTotalPages = new System.Windows.Forms.Label();
            
            this.tabControl1.SuspendLayout();
            this.tabPage1.SuspendLayout();
            this.grpQuestionInfo.SuspendLayout();
            this.grpSearch.SuspendLayout();
            this.grpResults.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numQuestionLevel)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numPage)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numSize)).BeginInit();
            this.SuspendLayout();
            
            // 
            // tabControl1
            // 
            this.tabControl1.Controls.Add(this.tabPage1);
            this.tabControl1.Controls.Add(this.tabPage2);
            this.tabControl1.Controls.Add(this.tabPage3);
            this.tabControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabControl1.Location = new System.Drawing.Point(0, 0);
            this.tabControl1.Name = "tabControl1";
            this.tabControl1.SelectedIndex = 0;
            this.tabControl1.Size = new System.Drawing.Size(1000, 600);
            this.tabControl1.TabIndex = 0;
            
            // 
            // tabPage1 - 题目管理
            // 
            this.tabPage1.Controls.Add(this.grpQuestionInfo);
            this.tabPage1.Controls.Add(this.grpSearch);
            this.tabPage1.Controls.Add(this.grpResults);
            this.tabPage1.Text = "题目管理";
            this.tabPage1.UseVisualStyleBackColor = true;
            
            // 
            // grpQuestionInfo - 题目信息组
            // 
            this.grpQuestionInfo.Controls.Add(this.lblUserId);
            this.grpQuestionInfo.Controls.Add(this.txtUserId);
            this.grpQuestionInfo.Controls.Add(this.lblSubject);
            this.grpQuestionInfo.Controls.Add(this.cmbSubject);
            this.grpQuestionInfo.Controls.Add(this.lblGrade);
            this.grpQuestionInfo.Controls.Add(this.cmbGrade);
            this.grpQuestionInfo.Controls.Add(this.lblQuestionId);
            this.grpQuestionInfo.Controls.Add(this.txtQuestionId);
            this.grpQuestionInfo.Controls.Add(this.lblQuestionLevel);
            this.grpQuestionInfo.Controls.Add(this.numQuestionLevel);
            this.grpQuestionInfo.Controls.Add(this.lblQuestionType);
            this.grpQuestionInfo.Controls.Add(this.cmbQuestionType);
            this.grpQuestionInfo.Controls.Add(this.lblQuestionContent);
            this.grpQuestionInfo.Controls.Add(this.txtQuestionContent);
            this.grpQuestionInfo.Controls.Add(this.btnAddQuestion);
            this.grpQuestionInfo.Controls.Add(this.btnGetQuestion);
            this.grpQuestionInfo.Location = new System.Drawing.Point(10, 10);
            this.grpQuestionInfo.Name = "grpQuestionInfo";
            this.grpQuestionInfo.Size = new System.Drawing.Size(970, 200);
            this.grpQuestionInfo.TabIndex = 0;
            this.grpQuestionInfo.TabStop = false;
            this.grpQuestionInfo.Text = "题目信息";
            
            // 用户ID
            this.lblUserId.AutoSize = true;
            this.lblUserId.Location = new System.Drawing.Point(20, 30);
            this.lblUserId.Name = "lblUserId";
            this.lblUserId.Size = new System.Drawing.Size(44, 15);
            this.lblUserId.TabIndex = 0;
            this.lblUserId.Text = "用户ID:";
            
            this.txtUserId.Location = new System.Drawing.Point(80, 27);
            this.txtUserId.Name = "txtUserId";
            this.txtUserId.Size = new System.Drawing.Size(150, 23);
            this.txtUserId.TabIndex = 1;
            this.txtUserId.Text = "test-user-001";
            
            // 学科
            this.lblSubject.AutoSize = true;
            this.lblSubject.Location = new System.Drawing.Point(250, 30);
            this.lblSubject.Name = "lblSubject";
            this.lblSubject.Size = new System.Drawing.Size(32, 15);
            this.lblSubject.TabIndex = 2;
            this.lblSubject.Text = "学科:";
            
            this.cmbSubject.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbSubject.FormattingEnabled = true;
            this.cmbSubject.Items.AddRange(new object[] { "1", "2", "3", "4", "5" });
            this.cmbSubject.Location = new System.Drawing.Point(290, 27);
            this.cmbSubject.Name = "cmbSubject";
            this.cmbSubject.Size = new System.Drawing.Size(80, 23);
            this.cmbSubject.TabIndex = 3;
            this.cmbSubject.SelectedIndex = 0;
            
            // 年级
            this.lblGrade.AutoSize = true;
            this.lblGrade.Location = new System.Drawing.Point(390, 30);
            this.lblGrade.Name = "lblGrade";
            this.lblGrade.Size = new System.Drawing.Size(32, 15);
            this.lblGrade.TabIndex = 4;
            this.lblGrade.Text = "年级:";
            
            this.cmbGrade.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbGrade.FormattingEnabled = true;
            this.cmbGrade.Items.AddRange(new object[] { "1", "2", "3", "4", "5", "6" });
            this.cmbGrade.Location = new System.Drawing.Point(430, 27);
            this.cmbGrade.Name = "cmbGrade";
            this.cmbGrade.Size = new System.Drawing.Size(80, 23);
            this.cmbGrade.TabIndex = 5;
            this.cmbGrade.SelectedIndex = 0;
            
            // 题目ID
            this.lblQuestionId.AutoSize = true;
            this.lblQuestionId.Location = new System.Drawing.Point(20, 70);
            this.lblQuestionId.Name = "lblQuestionId";
            this.lblQuestionId.Size = new System.Drawing.Size(56, 15);
            this.lblQuestionId.TabIndex = 6;
            this.lblQuestionId.Text = "题目ID:";
            
            this.txtQuestionId.Location = new System.Drawing.Point(80, 67);
            this.txtQuestionId.Name = "txtQuestionId";
            this.txtQuestionId.Size = new System.Drawing.Size(200, 23);
            this.txtQuestionId.TabIndex = 7;
            
            // 难度等级
            this.lblQuestionLevel.AutoSize = true;
            this.lblQuestionLevel.Location = new System.Drawing.Point(300, 70);
            this.lblQuestionLevel.Name = "lblQuestionLevel";
            this.lblQuestionLevel.Size = new System.Drawing.Size(56, 15);
            this.lblQuestionLevel.TabIndex = 8;
            this.lblQuestionLevel.Text = "难度等级:";
            
            this.numQuestionLevel.Location = new System.Drawing.Point(360, 67);
            this.numQuestionLevel.Maximum = new decimal(new int[] { 10, 0, 0, 0 });
            this.numQuestionLevel.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numQuestionLevel.Name = "numQuestionLevel";
            this.numQuestionLevel.Size = new System.Drawing.Size(60, 23);
            this.numQuestionLevel.TabIndex = 9;
            this.numQuestionLevel.Value = new decimal(new int[] { 1, 0, 0, 0 });
            
            // 题目类型
            this.lblQuestionType.AutoSize = true;
            this.lblQuestionType.Location = new System.Drawing.Point(440, 70);
            this.lblQuestionType.Name = "lblQuestionType";
            this.lblQuestionType.Size = new System.Drawing.Size(56, 15);
            this.lblQuestionType.TabIndex = 10;
            this.lblQuestionType.Text = "题目类型:";
            
            this.cmbQuestionType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbQuestionType.FormattingEnabled = true;
            this.cmbQuestionType.Items.AddRange(new object[] { "1", "2", "3", "4", "5" });
            this.cmbQuestionType.Location = new System.Drawing.Point(500, 67);
            this.cmbQuestionType.Name = "cmbQuestionType";
            this.cmbQuestionType.Size = new System.Drawing.Size(80, 23);
            this.cmbQuestionType.TabIndex = 11;
            this.cmbQuestionType.SelectedIndex = 0;
            
            // 题目内容
            this.lblQuestionContent.AutoSize = true;
            this.lblQuestionContent.Location = new System.Drawing.Point(20, 110);
            this.lblQuestionContent.Name = "lblQuestionContent";
            this.lblQuestionContent.Size = new System.Drawing.Size(56, 15);
            this.lblQuestionContent.TabIndex = 12;
            this.lblQuestionContent.Text = "题目内容:";
            
            this.txtQuestionContent.Location = new System.Drawing.Point(80, 107);
            this.txtQuestionContent.Multiline = true;
            this.txtQuestionContent.Name = "txtQuestionContent";
            this.txtQuestionContent.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtQuestionContent.Size = new System.Drawing.Size(500, 60);
            this.txtQuestionContent.TabIndex = 13;
            
            // 按钮
            this.btnAddQuestion.Location = new System.Drawing.Point(600, 107);
            this.btnAddQuestion.Name = "btnAddQuestion";
            this.btnAddQuestion.Size = new System.Drawing.Size(100, 30);
            this.btnAddQuestion.TabIndex = 14;
            this.btnAddQuestion.Text = "添加题目";
            this.btnAddQuestion.UseVisualStyleBackColor = true;
            this.btnAddQuestion.Click += new System.EventHandler(this.btnAddQuestion_Click);
            
            this.btnGetQuestion.Location = new System.Drawing.Point(600, 147);
            this.btnGetQuestion.Name = "btnGetQuestion";
            this.btnGetQuestion.Size = new System.Drawing.Size(100, 30);
            this.btnGetQuestion.TabIndex = 15;
            this.btnGetQuestion.Text = "获取题目";
            this.btnGetQuestion.UseVisualStyleBackColor = true;
            this.btnGetQuestion.Click += new System.EventHandler(this.btnGetQuestion_Click);
            
            // 
            // grpSearch - 搜索组
            // 
            this.grpSearch.Controls.Add(this.lblSearchKeyword);
            this.grpSearch.Controls.Add(this.txtSearchKeyword);
            this.grpSearch.Controls.Add(this.lblPage);
            this.grpSearch.Controls.Add(this.numPage);
            this.grpSearch.Controls.Add(this.lblSize);
            this.grpSearch.Controls.Add(this.numSize);
            this.grpSearch.Controls.Add(this.btnSearchQuestions);
            this.grpSearch.Location = new System.Drawing.Point(10, 220);
            this.grpSearch.Name = "grpSearch";
            this.grpSearch.Size = new System.Drawing.Size(970, 80);
            this.grpSearch.TabIndex = 1;
            this.grpSearch.TabStop = false;
            this.grpSearch.Text = "搜索条件";
            
            this.lblSearchKeyword.AutoSize = true;
            this.lblSearchKeyword.Location = new System.Drawing.Point(20, 35);
            this.lblSearchKeyword.Name = "lblSearchKeyword";
            this.lblSearchKeyword.Size = new System.Drawing.Size(44, 15);
            this.lblSearchKeyword.TabIndex = 0;
            this.lblSearchKeyword.Text = "关键字:";
            
            this.txtSearchKeyword.Location = new System.Drawing.Point(80, 32);
            this.txtSearchKeyword.Name = "txtSearchKeyword";
            this.txtSearchKeyword.Size = new System.Drawing.Size(200, 23);
            this.txtSearchKeyword.TabIndex = 1;
            
            this.lblPage.AutoSize = true;
            this.lblPage.Location = new System.Drawing.Point(300, 35);
            this.lblPage.Name = "lblPage";
            this.lblPage.Size = new System.Drawing.Size(32, 15);
            this.lblPage.TabIndex = 2;
            this.lblPage.Text = "页码:";
            
            this.numPage.Location = new System.Drawing.Point(340, 32);
            this.numPage.Maximum = new decimal(new int[] { 9999, 0, 0, 0 });
            this.numPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numPage.Name = "numPage";
            this.numPage.Size = new System.Drawing.Size(60, 23);
            this.numPage.TabIndex = 3;
            this.numPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
            
            this.lblSize.AutoSize = true;
            this.lblSize.Location = new System.Drawing.Point(420, 35);
            this.lblSize.Name = "lblSize";
            this.lblSize.Size = new System.Drawing.Size(32, 15);
            this.lblSize.TabIndex = 4;
            this.lblSize.Text = "页大小:";
            
            this.numSize.Location = new System.Drawing.Point(460, 32);
            this.numSize.Maximum = new decimal(new int[] { 100, 0, 0, 0 });
            this.numSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numSize.Name = "numSize";
            this.numSize.Size = new System.Drawing.Size(60, 23);
            this.numSize.TabIndex = 5;
            this.numSize.Value = new decimal(new int[] { 20, 0, 0, 0 });
            
            this.btnSearchQuestions.Location = new System.Drawing.Point(540, 30);
            this.btnSearchQuestions.Name = "btnSearchQuestions";
            this.btnSearchQuestions.Size = new System.Drawing.Size(100, 30);
            this.btnSearchQuestions.TabIndex = 6;
            this.btnSearchQuestions.Text = "搜索题目";
            this.btnSearchQuestions.UseVisualStyleBackColor = true;
            this.btnSearchQuestions.Click += new System.EventHandler(this.btnSearchQuestions_Click);
            
            // 
            // grpResults - 结果组
            // 
            this.grpResults.Controls.Add(this.lstQuestions);
            this.grpResults.Controls.Add(this.lblTotalCount);
            this.grpResults.Controls.Add(this.lblTotalPages);
            this.grpResults.Location = new System.Drawing.Point(10, 310);
            this.grpResults.Name = "grpResults";
            this.grpResults.Size = new System.Drawing.Size(970, 280);
            this.grpResults.TabIndex = 2;
            this.grpResults.TabStop = false;
            this.grpResults.Text = "搜索结果";
            
            this.lstQuestions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lstQuestions.FormattingEnabled = true;
            this.lstQuestions.ItemHeight = 15;
            this.lstQuestions.Location = new System.Drawing.Point(3, 19);
            this.lstQuestions.Name = "lstQuestions";
            this.lstQuestions.Size = new System.Drawing.Size(964, 258);
            this.lstQuestions.TabIndex = 0;
            
            this.lblTotalCount.AutoSize = true;
            this.lblTotalCount.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.lblTotalCount.Location = new System.Drawing.Point(3, 262);
            this.lblTotalCount.Name = "lblTotalCount";
            this.lblTotalCount.Size = new System.Drawing.Size(44, 15);
            this.lblTotalCount.TabIndex = 1;
            this.lblTotalCount.Text = "总数: 0";
            
            this.lblTotalPages.AutoSize = true;
            this.lblTotalPages.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.lblTotalPages.Location = new System.Drawing.Point(3, 247);
            this.lblTotalPages.Name = "lblTotalPages";
            this.lblTotalPages.Size = new System.Drawing.Size(56, 15);
            this.lblTotalPages.TabIndex = 2;
            this.lblTotalPages.Text = "总页数: 0";
            
            // 
            // tabPage2
            // 
            this.tabPage2.Text = "知识点管理";
            this.tabPage2.UseVisualStyleBackColor = true;
            // 
            // tabPage3
            // 
            this.tabPage3.Text = "题目知识点关联";
            this.tabPage3.UseVisualStyleBackColor = true;
            // 
            // lblStatus
            // 
            this.lblStatus.AutoSize = true;
            this.lblStatus.Location = new System.Drawing.Point(10, 10);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(100, 15);
            this.lblStatus.TabIndex = 0;
            this.lblStatus.Text = "状态: 未连接";
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1000, 600);
            this.Controls.Add(this.lblStatus);
            this.Controls.Add(this.tabControl1);
            this.Name = "Form1";
            this.Text = "gRPC Library 测试客户端";
            this.tabControl1.ResumeLayout(false);
            this.tabPage1.ResumeLayout(false);
            this.grpQuestionInfo.ResumeLayout(false);
            this.grpQuestionInfo.PerformLayout();
            this.grpSearch.ResumeLayout(false);
            this.grpSearch.PerformLayout();
            this.grpResults.ResumeLayout(false);
            this.grpResults.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numQuestionLevel)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numPage)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numSize)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();
    }

    #endregion

        private System.Windows.Forms.TabControl tabControl1;
        private System.Windows.Forms.TabPage tabPage1;
        private System.Windows.Forms.TabPage tabPage2;
        private System.Windows.Forms.TabPage tabPage3;
        private System.Windows.Forms.Label lblStatus;
        
        // 题目管理控件
        private System.Windows.Forms.GroupBox grpQuestionInfo;
        private System.Windows.Forms.Label lblUserId;
        private System.Windows.Forms.TextBox txtUserId;
        private System.Windows.Forms.Label lblSubject;
        private System.Windows.Forms.ComboBox cmbSubject;
        private System.Windows.Forms.Label lblGrade;
        private System.Windows.Forms.ComboBox cmbGrade;
        private System.Windows.Forms.Label lblQuestionId;
        private System.Windows.Forms.TextBox txtQuestionId;
        private System.Windows.Forms.Label lblQuestionLevel;
        private System.Windows.Forms.NumericUpDown numQuestionLevel;
        private System.Windows.Forms.Label lblQuestionType;
        private System.Windows.Forms.ComboBox cmbQuestionType;
        private System.Windows.Forms.Label lblQuestionContent;
        private System.Windows.Forms.TextBox txtQuestionContent;
        private System.Windows.Forms.Button btnAddQuestion;
        private System.Windows.Forms.Button btnGetQuestion;
        
        private System.Windows.Forms.GroupBox grpSearch;
        private System.Windows.Forms.Label lblSearchKeyword;
        private System.Windows.Forms.TextBox txtSearchKeyword;
        private System.Windows.Forms.Label lblPage;
        private System.Windows.Forms.NumericUpDown numPage;
        private System.Windows.Forms.Label lblSize;
        private System.Windows.Forms.NumericUpDown numSize;
        private System.Windows.Forms.Button btnSearchQuestions;
        
        private System.Windows.Forms.GroupBox grpResults;
        private System.Windows.Forms.ListBox lstQuestions;
        private System.Windows.Forms.Label lblTotalCount;
        private System.Windows.Forms.Label lblTotalPages;
    }
}