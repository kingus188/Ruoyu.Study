namespace Ruoyu.Study.Grpc.Vocabulary.Test;

partial class MainForm
{
    /// <summary>
    /// 必需的设计器变量。
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    /// 清理所有正在使用的资源。
    /// </summary>
    /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows 窗体设计器生成的代码

    /// <summary>
    /// 设计器支持所需的方法 - 不要修改
    /// 使用代码编辑器修改此方法的内容。
    /// </summary>
    private void InitializeComponent()
    {
        tabControl1 = new TabControl();
        tabPage1 = new TabPage();
        btnGetVocabulary = new Button();
        label3 = new Label();
        txtBookId = new TextBox();
        label2 = new Label();
        txtWordId = new TextBox();
        tabPage2 = new TabPage();
        btnSearchVocabulary = new Button();
        nudSearchSize = new NumericUpDown();
        label8 = new Label();
        nudSearchPage = new NumericUpDown();
        label7 = new Label();
        txtSearchKeyword = new TextBox();
        label6 = new Label();
        tabPage3 = new TabPage();
        btnGetQuestion = new Button();
        chkChineseToEnglish = new CheckBox();
        label5 = new Label();
        txtQuestionBookId = new TextBox();
        label4 = new Label();
        txtQuestionWordId = new TextBox();
        tabPage4 = new TabPage();
        label1 = new Label();
        txtStatus = new TextBox();
        rtbResult = new RichTextBox();
        tabControl1.SuspendLayout();
        tabPage1.SuspendLayout();
        tabPage2.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)nudSearchSize).BeginInit();
        ((System.ComponentModel.ISupportInitialize)nudSearchPage).BeginInit();
        tabPage3.SuspendLayout();
        SuspendLayout();
        // 
        // tabControl1
        // 
        tabControl1.Controls.Add(tabPage1);
        tabControl1.Controls.Add(tabPage2);
        tabControl1.Controls.Add(tabPage3);
        tabControl1.Controls.Add(tabPage4);
        tabControl1.Dock = DockStyle.Fill;
        tabControl1.Location = new Point(0, 0);
        tabControl1.Margin = new Padding(5, 5, 5, 5);
        tabControl1.Name = "tabControl1";
        tabControl1.SelectedIndex = 0;
        tabControl1.Size = new Size(1200, 542);
        tabControl1.TabIndex = 0;
        // 
        // tabPage1
        // 
        tabPage1.Controls.Add(btnGetVocabulary);
        tabPage1.Controls.Add(label3);
        tabPage1.Controls.Add(txtBookId);
        tabPage1.Controls.Add(label2);
        tabPage1.Controls.Add(txtWordId);
        tabPage1.Location = new Point(4, 29);
        tabPage1.Margin = new Padding(5, 5, 5, 5);
        tabPage1.Name = "tabPage1";
        tabPage1.Padding = new Padding(5, 5, 5, 5);
        tabPage1.Size = new Size(1192, 509);
        tabPage1.TabIndex = 0;
        tabPage1.Text = "获取词汇(Get)";
        tabPage1.UseVisualStyleBackColor = true;
        // 
        // btnGetVocabulary
        // 
        btnGetVocabulary.Location = new Point(450, 100);
        btnGetVocabulary.Margin = new Padding(5, 5, 5, 5);
        btnGetVocabulary.Name = "btnGetVocabulary";
        btnGetVocabulary.Size = new Size(150, 49);
        btnGetVocabulary.TabIndex = 4;
        btnGetVocabulary.Text = "获取词汇";
        btnGetVocabulary.UseVisualStyleBackColor = true;
        btnGetVocabulary.Click += btnGetVocabulary_Click;
        // 
        // label3
        // 
        label3.AutoSize = true;
        label3.Location = new Point(30, 116);
        label3.Margin = new Padding(5, 0, 5, 0);
        label3.Name = "label3";
        label3.Size = new Size(84, 20);
        label3.TabIndex = 3;
        label3.Text = "单词本ID：";
        // 
        // txtBookId
        // 
        txtBookId.Location = new Point(135, 108);
        txtBookId.Margin = new Padding(5, 5, 5, 5);
        txtBookId.Name = "txtBookId";
        txtBookId.Size = new Size(298, 27);
        txtBookId.TabIndex = 2;
        // 
        // label2
        // 
        label2.AutoSize = true;
        label2.Location = new Point(30, 49);
        label2.Margin = new Padding(5, 0, 5, 0);
        label2.Name = "label2";
        label2.Size = new Size(69, 20);
        label2.TabIndex = 1;
        label2.Text = "单词ID：";
        // 
        // txtWordId
        // 
        txtWordId.Location = new Point(135, 41);
        txtWordId.Margin = new Padding(5, 5, 5, 5);
        txtWordId.Name = "txtWordId";
        txtWordId.Size = new Size(298, 27);
        txtWordId.TabIndex = 0;
        // 
        // tabPage2
        // 
        tabPage2.Controls.Add(btnSearchVocabulary);
        tabPage2.Controls.Add(nudSearchSize);
        tabPage2.Controls.Add(label8);
        tabPage2.Controls.Add(nudSearchPage);
        tabPage2.Controls.Add(label7);
        tabPage2.Controls.Add(txtSearchKeyword);
        tabPage2.Controls.Add(label6);
        tabPage2.Location = new Point(4, 29);
        tabPage2.Margin = new Padding(5, 5, 5, 5);
        tabPage2.Name = "tabPage2";
        tabPage2.Padding = new Padding(5, 5, 5, 5);
        tabPage2.Size = new Size(1192, 687);
        tabPage2.TabIndex = 1;
        tabPage2.Text = "搜索词汇(Search)";
        tabPage2.UseVisualStyleBackColor = true;
        // 
        // btnSearchVocabulary
        // 
        btnSearchVocabulary.Location = new Point(450, 133);
        btnSearchVocabulary.Margin = new Padding(5, 5, 5, 5);
        btnSearchVocabulary.Name = "btnSearchVocabulary";
        btnSearchVocabulary.Size = new Size(150, 49);
        btnSearchVocabulary.TabIndex = 6;
        btnSearchVocabulary.Text = "搜索词汇";
        btnSearchVocabulary.UseVisualStyleBackColor = true;
        btnSearchVocabulary.Click += btnSearchVocabulary_Click;
        // 
        // nudSearchSize
        // 
        nudSearchSize.Location = new Point(345, 141);
        nudSearchSize.Margin = new Padding(5, 5, 5, 5);
        nudSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        nudSearchSize.Name = "nudSearchSize";
        nudSearchSize.Size = new Size(90, 27);
        nudSearchSize.TabIndex = 5;
        nudSearchSize.Value = new decimal(new int[] { 20, 0, 0, 0 });
        // 
        // label8
        // 
        label8.AutoSize = true;
        label8.Location = new Point(285, 151);
        label8.Margin = new Padding(5, 0, 5, 0);
        label8.Name = "label8";
        label8.Size = new Size(54, 20);
        label8.TabIndex = 4;
        label8.Text = "每页：";
        // 
        // nudSearchPage
        // 
        nudSearchPage.Location = new Point(180, 141);
        nudSearchPage.Margin = new Padding(5, 5, 5, 5);
        nudSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        nudSearchPage.Name = "nudSearchPage";
        nudSearchPage.Size = new Size(90, 27);
        nudSearchPage.TabIndex = 3;
        nudSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
        // 
        // label7
        // 
        label7.AutoSize = true;
        label7.Location = new Point(120, 151);
        label7.Margin = new Padding(5, 0, 5, 0);
        label7.Name = "label7";
        label7.Size = new Size(54, 20);
        label7.TabIndex = 2;
        label7.Text = "页码：";
        // 
        // txtSearchKeyword
        // 
        txtSearchKeyword.Location = new Point(120, 49);
        txtSearchKeyword.Margin = new Padding(5, 5, 5, 5);
        txtSearchKeyword.Name = "txtSearchKeyword";
        txtSearchKeyword.Size = new Size(298, 27);
        txtSearchKeyword.TabIndex = 1;
        // 
        // label6
        // 
        label6.AutoSize = true;
        label6.Location = new Point(30, 59);
        label6.Margin = new Padding(5, 0, 5, 0);
        label6.Name = "label6";
        label6.Size = new Size(99, 20);
        label6.TabIndex = 0;
        label6.Text = "搜索关键词：";
        // 
        // tabPage3
        // 
        tabPage3.Controls.Add(btnGetQuestion);
        tabPage3.Controls.Add(chkChineseToEnglish);
        tabPage3.Controls.Add(label5);
        tabPage3.Controls.Add(txtQuestionBookId);
        tabPage3.Controls.Add(label4);
        tabPage3.Controls.Add(txtQuestionWordId);
        tabPage3.Location = new Point(4, 29);
        tabPage3.Margin = new Padding(5, 5, 5, 5);
        tabPage3.Name = "tabPage3";
        tabPage3.Padding = new Padding(5, 5, 5, 5);
        tabPage3.Size = new Size(1192, 687);
        tabPage3.TabIndex = 2;
        tabPage3.Text = "获取题目(GetQuestion)";
        tabPage3.UseVisualStyleBackColor = true;
        // 
        // btnGetQuestion
        // 
        btnGetQuestion.Location = new Point(450, 133);
        btnGetQuestion.Margin = new Padding(5, 5, 5, 5);
        btnGetQuestion.Name = "btnGetQuestion";
        btnGetQuestion.Size = new Size(150, 49);
        btnGetQuestion.TabIndex = 5;
        btnGetQuestion.Text = "获取题目";
        btnGetQuestion.UseVisualStyleBackColor = true;
        btnGetQuestion.Click += btnGetQuestion_Click;
        // 
        // chkChineseToEnglish
        // 
        chkChineseToEnglish.AutoSize = true;
        chkChineseToEnglish.Location = new Point(135, 141);
        chkChineseToEnglish.Margin = new Padding(5, 5, 5, 5);
        chkChineseToEnglish.Name = "chkChineseToEnglish";
        chkChineseToEnglish.Size = new Size(146, 24);
        chkChineseToEnglish.TabIndex = 4;
        chkChineseToEnglish.Text = "中文选英文(反向)";
        chkChineseToEnglish.UseVisualStyleBackColor = true;
        // 
        // label5
        // 
        label5.AutoSize = true;
        label5.Location = new Point(30, 92);
        label5.Margin = new Padding(5, 0, 5, 0);
        label5.Name = "label5";
        label5.Size = new Size(84, 20);
        label5.TabIndex = 3;
        label5.Text = "单词本ID：";
        // 
        // txtQuestionBookId
        // 
        txtQuestionBookId.Location = new Point(135, 84);
        txtQuestionBookId.Margin = new Padding(5, 5, 5, 5);
        txtQuestionBookId.Name = "txtQuestionBookId";
        txtQuestionBookId.Size = new Size(298, 27);
        txtQuestionBookId.TabIndex = 2;
        // 
        // label4
        // 
        label4.AutoSize = true;
        label4.Location = new Point(30, 33);
        label4.Margin = new Padding(5, 0, 5, 0);
        label4.Name = "label4";
        label4.Size = new Size(69, 20);
        label4.TabIndex = 1;
        label4.Text = "单词ID：";
        // 
        // txtQuestionWordId
        // 
        txtQuestionWordId.Location = new Point(135, 25);
        txtQuestionWordId.Margin = new Padding(5, 5, 5, 5);
        txtQuestionWordId.Name = "txtQuestionWordId";
        txtQuestionWordId.Size = new Size(298, 27);
        txtQuestionWordId.TabIndex = 0;
        // 
        // tabPage4
        // 
        tabPage4.Location = new Point(4, 29);
        tabPage4.Margin = new Padding(5, 5, 5, 5);
        tabPage4.Name = "tabPage4";
        tabPage4.Padding = new Padding(5, 5, 5, 5);
        tabPage4.Size = new Size(1192, 687);
        tabPage4.TabIndex = 3;
        tabPage4.Text = "单词本管理";
        tabPage4.UseVisualStyleBackColor = true;
        // 
        // label1
        // 
        label1.Dock = DockStyle.Bottom;
        label1.Location = new Point(0, 569);
        label1.Margin = new Padding(5, 0, 5, 0);
        label1.Name = "label1";
        label1.Size = new Size(1200, 20);
        label1.TabIndex = 1;
        label1.Text = "状态：";
        // 
        // txtStatus
        // 
        txtStatus.Dock = DockStyle.Bottom;
        txtStatus.Location = new Point(0, 542);
        txtStatus.Margin = new Padding(5, 5, 5, 5);
        txtStatus.Name = "txtStatus";
        txtStatus.ReadOnly = true;
        txtStatus.Size = new Size(1200, 27);
        txtStatus.TabIndex = 2;
        // 
        // rtbResult
        // 
        rtbResult.Location = new Point(0, 0);
        rtbResult.Name = "rtbResult";
        rtbResult.ReadOnly = true;
        rtbResult.Size = new Size(0, 0);
        rtbResult.TabIndex = 3;
        rtbResult.Text = "";
        rtbResult.Visible = false;
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(9F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1200, 589);
        Controls.Add(tabControl1);
        Controls.Add(txtStatus);
        Controls.Add(label1);
        Margin = new Padding(5, 5, 5, 5);
        Name = "MainForm";
        Text = "词汇服务测试程序";
        tabControl1.ResumeLayout(false);
        tabPage1.ResumeLayout(false);
        tabPage1.PerformLayout();
        tabPage2.ResumeLayout(false);
        tabPage2.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)nudSearchSize).EndInit();
        ((System.ComponentModel.ISupportInitialize)nudSearchPage).EndInit();
        tabPage3.ResumeLayout(false);
        tabPage3.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private System.Windows.Forms.TabControl tabControl1;
    private System.Windows.Forms.TabPage tabPage1;
    private System.Windows.Forms.Button btnGetVocabulary;
    private System.Windows.Forms.Label label3;
    private System.Windows.Forms.TextBox txtBookId;
    private System.Windows.Forms.Label label2;
    private System.Windows.Forms.TextBox txtWordId;
    private System.Windows.Forms.TabPage tabPage2;
    private System.Windows.Forms.Button btnSearchVocabulary;
    private System.Windows.Forms.NumericUpDown nudSearchSize;
    private System.Windows.Forms.Label label8;
    private System.Windows.Forms.NumericUpDown nudSearchPage;
    private System.Windows.Forms.Label label7;
    private System.Windows.Forms.TextBox txtSearchKeyword;
    private System.Windows.Forms.Label label6;
    private System.Windows.Forms.TabPage tabPage3;
    private System.Windows.Forms.Button btnGetQuestion;
    private System.Windows.Forms.CheckBox chkChineseToEnglish;
    private System.Windows.Forms.Label label5;
    private System.Windows.Forms.TextBox txtQuestionBookId;
    private System.Windows.Forms.Label label4;
    private System.Windows.Forms.TextBox txtQuestionWordId;
    private System.Windows.Forms.Label label1;
    private System.Windows.Forms.TextBox txtStatus;
    private System.Windows.Forms.RichTextBox rtbResult;
    private System.Windows.Forms.TabPage tabPage4;
    private Ruoyu.Study.Vocabulary.Test.Controls.CtlBookManager bookManager;
}