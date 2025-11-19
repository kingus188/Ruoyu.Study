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
            this.tabControl1 = new System.Windows.Forms.TabControl();
            this.tabPage1 = new System.Windows.Forms.TabPage();
            this.btnGetVocabulary = new System.Windows.Forms.Button();
            this.label3 = new System.Windows.Forms.Label();
            this.txtBookId = new System.Windows.Forms.TextBox();
            this.label2 = new System.Windows.Forms.Label();
            this.txtWordId = new System.Windows.Forms.TextBox();
            this.tabPage2 = new System.Windows.Forms.TabPage();
            this.btnSearchVocabulary = new System.Windows.Forms.Button();
            this.nudSearchSize = new System.Windows.Forms.NumericUpDown();
            this.label8 = new System.Windows.Forms.Label();
            this.nudSearchPage = new System.Windows.Forms.NumericUpDown();
            this.label7 = new System.Windows.Forms.Label();
            this.txtSearchKeyword = new System.Windows.Forms.TextBox();
            this.label6 = new System.Windows.Forms.Label();
            this.tabPage3 = new System.Windows.Forms.TabPage();
            this.btnGetQuestion = new System.Windows.Forms.Button();
            this.chkChineseToEnglish = new System.Windows.Forms.CheckBox();
            this.label5 = new System.Windows.Forms.Label();
            this.txtQuestionBookId = new System.Windows.Forms.TextBox();
            this.label4 = new System.Windows.Forms.Label();
            this.txtQuestionWordId = new System.Windows.Forms.TextBox();
            this.label1 = new System.Windows.Forms.Label();
            this.txtStatus = new System.Windows.Forms.TextBox();
            this.rtbResult = new System.Windows.Forms.RichTextBox();
            this.tabPage4 = new System.Windows.Forms.TabPage();
            // 单词本管理相关的旧按钮控件实例化已移除
            // 单词本管理相关的旧控件实例化已移除
        this.tabControl1.SuspendLayout();
        this.tabPage1.SuspendLayout();
        this.tabPage2.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudSearchSize)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudSearchPage)).BeginInit();
        this.tabPage3.SuspendLayout();
        this.SuspendLayout();
        // 
        // tabControl1
        // 
        this.tabControl1.Controls.Add(this.tabPage1);
        this.tabControl1.Controls.Add(this.tabPage2);
        this.tabControl1.Controls.Add(this.tabPage3);
        this.tabControl1.Controls.Add(this.tabPage4);
        this.tabControl1.Dock = System.Windows.Forms.DockStyle.Top;
        this.tabControl1.Location = new System.Drawing.Point(0, 0);
        this.tabControl1.Name = "tabControl1";
        this.tabControl1.SelectedIndex = 0;
        this.tabControl1.Size = new System.Drawing.Size(800, 150);
        this.tabControl1.TabIndex = 0;
        // 
        // tabPage1
        // 
        this.tabPage1.Controls.Add(this.btnGetVocabulary);
        this.tabPage1.Controls.Add(this.label3);
        this.tabPage1.Controls.Add(this.txtBookId);
        this.tabPage1.Controls.Add(this.label2);
        this.tabPage1.Controls.Add(this.txtWordId);
        this.tabPage1.Location = new System.Drawing.Point(4, 22);
        this.tabPage1.Name = "tabPage1";
        this.tabPage1.Padding = new System.Windows.Forms.Padding(3);
        this.tabPage1.Size = new System.Drawing.Size(792, 124);
        this.tabPage1.TabIndex = 0;
        this.tabPage1.Text = "获取词汇(Get)";
        this.tabPage1.UseVisualStyleBackColor = true;
        // 
        // btnGetVocabulary
        // 
        this.btnGetVocabulary.Location = new System.Drawing.Point(300, 60);
        this.btnGetVocabulary.Name = "btnGetVocabulary";
        this.btnGetVocabulary.Size = new System.Drawing.Size(100, 30);
        this.btnGetVocabulary.TabIndex = 4;
        this.btnGetVocabulary.Text = "获取词汇";
        this.btnGetVocabulary.UseVisualStyleBackColor = true;
        this.btnGetVocabulary.Click += new System.EventHandler(this.btnGetVocabulary_Click);
        // 
        // label3
        // 
        this.label3.AutoSize = true;
        this.label3.Location = new System.Drawing.Point(20, 70);
        this.label3.Name = "label3";
        this.label3.Size = new System.Drawing.Size(65, 12);
        this.label3.TabIndex = 3;
        this.label3.Text = "单词本ID：";
        // 
        // txtBookId
        // 
        this.txtBookId.Location = new System.Drawing.Point(90, 65);
        this.txtBookId.Name = "txtBookId";
        this.txtBookId.Size = new System.Drawing.Size(200, 21);
        this.txtBookId.TabIndex = 2;
        // 
        // label2
        // 
        this.label2.AutoSize = true;
        this.label2.Location = new System.Drawing.Point(20, 30);
        this.label2.Name = "label2";
        this.label2.Size = new System.Drawing.Size(49, 12);
        this.label2.TabIndex = 1;
        this.label2.Text = "单词ID：";
        // 
        // txtWordId
        // 
        this.txtWordId.Location = new System.Drawing.Point(90, 25);
        this.txtWordId.Name = "txtWordId";
        this.txtWordId.Size = new System.Drawing.Size(200, 21);
        this.txtWordId.TabIndex = 0;
        // 
        // tabPage2
        // 
        this.tabPage2.Controls.Add(this.btnSearchVocabulary);
        this.tabPage2.Controls.Add(this.nudSearchSize);
        this.tabPage2.Controls.Add(this.label8);
        this.tabPage2.Controls.Add(this.nudSearchPage);
        this.tabPage2.Controls.Add(this.label7);
        this.tabPage2.Controls.Add(this.txtSearchKeyword);
        this.tabPage2.Controls.Add(this.label6);
        this.tabPage2.Location = new System.Drawing.Point(4, 22);
        this.tabPage2.Name = "tabPage2";
        this.tabPage2.Padding = new System.Windows.Forms.Padding(3);
        this.tabPage2.Size = new System.Drawing.Size(792, 124);
        this.tabPage2.TabIndex = 1;
        this.tabPage2.Text = "搜索词汇(Search)";
        this.tabPage2.UseVisualStyleBackColor = true;
        // 
        // btnSearchVocabulary
        // 
        this.btnSearchVocabulary.Location = new System.Drawing.Point(300, 80);
        this.btnSearchVocabulary.Name = "btnSearchVocabulary";
        this.btnSearchVocabulary.Size = new System.Drawing.Size(100, 30);
        this.btnSearchVocabulary.TabIndex = 6;
        this.btnSearchVocabulary.Text = "搜索词汇";
        this.btnSearchVocabulary.UseVisualStyleBackColor = true;
        this.btnSearchVocabulary.Click += new System.EventHandler(this.btnSearchVocabulary_Click);
        // 
        // nudSearchSize
        // 
        this.nudSearchSize.Location = new System.Drawing.Point(230, 85);
        this.nudSearchSize.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudSearchSize.Name = "nudSearchSize";
        this.nudSearchSize.Size = new System.Drawing.Size(60, 21);
        this.nudSearchSize.TabIndex = 5;
        this.nudSearchSize.Value = new decimal(new int[] { 20, 0, 0, 0 });
        // 
        // label8
        // 
        this.label8.AutoSize = true;
        this.label8.Location = new System.Drawing.Point(190, 90);
        this.label8.Name = "label8";
        this.label8.Size = new System.Drawing.Size(41, 12);
        this.label8.TabIndex = 4;
        this.label8.Text = "每页：";
        // 
        // nudSearchPage
        // 
        this.nudSearchPage.Location = new System.Drawing.Point(120, 85);
        this.nudSearchPage.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.nudSearchPage.Name = "nudSearchPage";
        this.nudSearchPage.Size = new System.Drawing.Size(60, 21);
        this.nudSearchPage.TabIndex = 3;
        this.nudSearchPage.Value = new decimal(new int[] { 1, 0, 0, 0 });
        // 
        // label7
        // 
        this.label7.AutoSize = true;
        this.label7.Location = new System.Drawing.Point(80, 90);
        this.label7.Name = "label7";
        this.label7.Size = new System.Drawing.Size(41, 12);
        this.label7.TabIndex = 2;
        this.label7.Text = "页码：";
        // 
        // txtSearchKeyword
        // 
        this.txtSearchKeyword.Location = new System.Drawing.Point(80, 30);
        this.txtSearchKeyword.Name = "txtSearchKeyword";
        this.txtSearchKeyword.Size = new System.Drawing.Size(200, 21);
        this.txtSearchKeyword.TabIndex = 1;
        // 
        // label6
        // 
        this.label6.AutoSize = true;
        this.label6.Location = new System.Drawing.Point(20, 35);
        this.label6.Name = "label6";
        this.label6.Size = new System.Drawing.Size(65, 12);
        this.label6.TabIndex = 0;
        this.label6.Text = "搜索关键词：";
        // 
        // tabPage3
        // 
        this.tabPage3.Controls.Add(this.btnGetQuestion);
        this.tabPage3.Controls.Add(this.chkChineseToEnglish);
        this.tabPage3.Controls.Add(this.label5);
        this.tabPage3.Controls.Add(this.txtQuestionBookId);
        this.tabPage3.Controls.Add(this.label4);
        this.tabPage3.Controls.Add(this.txtQuestionWordId);
        this.tabPage3.Location = new System.Drawing.Point(4, 22);
        this.tabPage3.Name = "tabPage3";
        this.tabPage3.Padding = new System.Windows.Forms.Padding(3);
        this.tabPage3.Size = new System.Drawing.Size(792, 124);
        this.tabPage3.TabIndex = 2;
        this.tabPage3.Text = "获取题目(GetQuestion)";
        this.tabPage3.UseVisualStyleBackColor = true;
        // 
        // tabPage4
        // 
        // vocabularyBookManager将在InitializeUserControls方法中手动添加
        this.tabPage4.Location = new System.Drawing.Point(4, 22);
        this.tabPage4.Name = "tabPage4";
        this.tabPage4.Padding = new System.Windows.Forms.Padding(3);
        this.tabPage4.Size = new System.Drawing.Size(792, 124);
        this.tabPage4.TabIndex = 3;
        this.tabPage4.Text = "单词本管理";
        this.tabPage4.UseVisualStyleBackColor = true;
        // vocabularyBookManager将在InitializeUserControls方法中手动添加
        // 
        // btnGetQuestion
        // 
        this.btnGetQuestion.Location = new System.Drawing.Point(300, 80);
        this.btnGetQuestion.Name = "btnGetQuestion";
        this.btnGetQuestion.Size = new System.Drawing.Size(100, 30);
        this.btnGetQuestion.TabIndex = 5;
        this.btnGetQuestion.Text = "获取题目";
        this.btnGetQuestion.UseVisualStyleBackColor = true;
        this.btnGetQuestion.Click += new System.EventHandler(this.btnGetQuestion_Click);
        // 
        // 单词本管理相关的控件定义已移除，改用用户控件实现
        // 
        // chkChineseToEnglish
        // 
        this.chkChineseToEnglish.AutoSize = true;
        this.chkChineseToEnglish.Location = new System.Drawing.Point(90, 85);
        this.chkChineseToEnglish.Name = "chkChineseToEnglish";
        this.chkChineseToEnglish.Size = new System.Drawing.Size(114, 16);
        this.chkChineseToEnglish.TabIndex = 4;
        this.chkChineseToEnglish.Text = "中文选英文(反向)";
        this.chkChineseToEnglish.UseVisualStyleBackColor = true;
        // 
        // label5
        // 
        this.label5.AutoSize = true;
        this.label5.Location = new System.Drawing.Point(20, 55);
        this.label5.Name = "label5";
        this.label5.Size = new System.Drawing.Size(65, 12);
        this.label5.TabIndex = 3;
        this.label5.Text = "单词本ID：";
        // 
        // txtQuestionBookId
        // 
        this.txtQuestionBookId.Location = new System.Drawing.Point(90, 50);
        this.txtQuestionBookId.Name = "txtQuestionBookId";
        this.txtQuestionBookId.Size = new System.Drawing.Size(200, 21);
        this.txtQuestionBookId.TabIndex = 2;
        // 
        // label4
        // 
        this.label4.AutoSize = true;
        this.label4.Location = new System.Drawing.Point(20, 20);
        this.label4.Name = "label4";
        this.label4.Size = new System.Drawing.Size(49, 12);
        this.label4.TabIndex = 1;
        this.label4.Text = "单词ID：";
        // 
        // txtQuestionWordId
        // 
        this.txtQuestionWordId.Location = new System.Drawing.Point(90, 15);
        this.txtQuestionWordId.Name = "txtQuestionWordId";
        this.txtQuestionWordId.Size = new System.Drawing.Size(200, 21);
        this.txtQuestionWordId.TabIndex = 0;
        // 
        // label1
        // 
        this.label1.AutoSize = true;
        this.label1.Location = new System.Drawing.Point(10, 160);
        this.label1.Name = "label1";
        this.label1.Size = new System.Drawing.Size(41, 12);
        this.label1.TabIndex = 1;
        this.label1.Text = "状态：";
        // 
        // txtStatus
        // 
        this.txtStatus.Location = new System.Drawing.Point(55, 155);
        this.txtStatus.Name = "txtStatus";
        this.txtStatus.ReadOnly = true;
        this.txtStatus.Size = new System.Drawing.Size(735, 21);
        this.txtStatus.TabIndex = 2;
        // 
        // rtbResult
        // 
        this.rtbResult.Dock = System.Windows.Forms.DockStyle.Bottom;
        this.rtbResult.Location = new System.Drawing.Point(0, 180);
        this.rtbResult.Name = "rtbResult";
        this.rtbResult.ReadOnly = true;
        this.rtbResult.Size = new System.Drawing.Size(800, 270);
        this.rtbResult.TabIndex = 3;
        this.rtbResult.Text = "";
        // 
        // MainForm
        // 
        this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        this.ClientSize = new System.Drawing.Size(800, 450);
        this.Controls.Add(this.rtbResult);
        this.Controls.Add(this.txtStatus);
        this.Controls.Add(this.label1);
        this.Controls.Add(this.tabControl1);
        this.Name = "MainForm";
        this.Text = "词汇服务测试程序";
        this.tabControl1.ResumeLayout(false);
        this.tabPage1.ResumeLayout(false);
        this.tabPage1.PerformLayout();
        this.tabPage2.ResumeLayout(false);
        this.tabPage2.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudSearchSize)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.nudSearchPage)).EndInit();
        this.tabPage3.ResumeLayout(false);
        this.tabPage3.PerformLayout();
        this.ResumeLayout(false);
        this.PerformLayout();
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
    private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookManager vocabularyBookManager;
    private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookListControl vocabularyBookListControl;
    private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookDetailControl vocabularyBookDetailControl;
}