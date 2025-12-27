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
        tabPageResult = new TabPage();
        label1 = new Label();
        txtStatus = new TextBox();
        rtbResult = new RichTextBox();
        tabPage2 = new TabPage();
        txtWord = new TextBox();
        label8 = new Label();
        txtPhonetic = new TextBox();
        label9 = new Label();
        txtPartOfSpeech = new TextBox();
        label10 = new Label();
        txtMeaning = new TextBox();
        label11 = new Label();
        txtExample = new TextBox();
        label12 = new Label();
        cmbBookId = new ComboBox();
        label13 = new Label();
        btnAddOrUpdateWord = new Button();
        tabControl1.SuspendLayout();
        tabPageResult.SuspendLayout();
        tabPage2.SuspendLayout();
        SuspendLayout();
        // 
        // tabControl1
        // 
        tabControl1.Controls.Add(tabPage1);
        tabControl1.Controls.Add(tabPage2);
        tabControl1.Controls.Add(tabPageResult);
        tabControl1.Dock = DockStyle.Fill;
        tabControl1.Location = new Point(0, 0);
        tabControl1.Margin = new Padding(5);
        tabControl1.Name = "tabControl1";
        tabControl1.SelectedIndex = 0;
        tabControl1.Size = new Size(1200, 542);
        tabControl1.TabIndex = 0;
        // 
        // tabPage1
        // 
        tabPage1.Location = new Point(4, 29);
        tabPage1.Margin = new Padding(5);
        tabPage1.Name = "tabPage1";
        tabPage1.Padding = new Padding(5);
        tabPage1.Size = new Size(1192, 509);
        tabPage1.TabIndex = 3;
        tabPage1.Text = "单词本管理";
        tabPage1.UseVisualStyleBackColor = true;
        // 
        // tabPageResult
        // 
        tabPageResult.Controls.Add(rtbResult);
        tabPageResult.Location = new Point(4, 29);
        tabPageResult.Margin = new Padding(5);
        tabPageResult.Name = "tabPageResult";
        tabPageResult.Padding = new Padding(5);
        tabPageResult.Size = new Size(1192, 509);
        tabPageResult.TabIndex = 4;
        tabPageResult.Text = "操作结果";
        tabPageResult.UseVisualStyleBackColor = true;
        // 
        // tabPage2
        // 
        tabPage2.Controls.Add(btnAddOrUpdateWord);
        tabPage2.Controls.Add(label12);
        tabPage2.Controls.Add(txtExample);
        tabPage2.Controls.Add(label11);
        tabPage2.Controls.Add(txtMeaning);
        tabPage2.Controls.Add(label10);
        tabPage2.Controls.Add(txtPartOfSpeech);
        tabPage2.Controls.Add(label9);
        tabPage2.Controls.Add(txtPhonetic);
        tabPage2.Controls.Add(label8);
        tabPage2.Controls.Add(txtWord);
        tabPage2.Controls.Add(cmbBookId);
        tabPage2.Controls.Add(label13);
        tabPage2.Location = new Point(4, 29);
        tabPage2.Margin = new Padding(5);
        tabPage2.Name = "tabPage2";
        tabPage2.Padding = new Padding(5);
        tabPage2.Size = new Size(1192, 509);
        tabPage2.TabIndex = 2;
        tabPage2.Text = "单词添加/修改";
        tabPage2.UseVisualStyleBackColor = true;
        // 
        // txtWord
        // 
        txtWord.Location = new Point(180, 50);
        txtWord.Margin = new Padding(5);
        txtWord.Name = "txtWord";
        txtWord.Size = new Size(300, 27);
        txtWord.TabIndex = 0;
        // 
        // label8
        // 
        label8.AutoSize = true;
        label8.Location = new Point(50, 53);
        label8.Margin = new Padding(5, 0, 5, 0);
        label8.Name = "label8";
        label8.Size = new Size(82, 20);
        label8.TabIndex = 1;
        label8.Text = "单词拼写：";
        // 
        // cmbBookId
        // 
        cmbBookId.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbBookId.FormattingEnabled = true;
        cmbBookId.Location = new Point(180, 100);
        cmbBookId.Margin = new Padding(5);
        cmbBookId.Name = "cmbBookId";
        cmbBookId.Size = new Size(300, 28);
        cmbBookId.TabIndex = 1;
        // 
        // label13
        // 
        label13.AutoSize = true;
        label13.Location = new Point(50, 103);
        label13.Margin = new Padding(5, 0, 5, 0);
        label13.Name = "label13";
        label13.Size = new Size(82, 20);
        label13.TabIndex = 2;
        label13.Text = "单词本：";
        // 
        // txtPhonetic
        // 
        txtPhonetic.Location = new Point(180, 150);
        txtPhonetic.Margin = new Padding(5);
        txtPhonetic.Name = "txtPhonetic";
        txtPhonetic.Size = new Size(300, 27);
        txtPhonetic.TabIndex = 3;
        // 
        // label9
        // 
        label9.AutoSize = true;
        label9.Location = new Point(50, 153);
        label9.Margin = new Padding(5, 0, 5, 0);
        label9.Name = "label9";
        label9.Size = new Size(63, 20);
        label9.TabIndex = 4;
        label9.Text = "音标：";
        // 
        // txtPartOfSpeech
        // 
        txtPartOfSpeech.Location = new Point(180, 200);
        txtPartOfSpeech.Margin = new Padding(5);
        txtPartOfSpeech.Name = "txtPartOfSpeech";
        txtPartOfSpeech.Size = new Size(300, 27);
        txtPartOfSpeech.TabIndex = 5;
        // 
        // label10
        // 
        label10.AutoSize = true;
        label10.Location = new Point(50, 203);
        label10.Margin = new Padding(5, 0, 5, 0);
        label10.Name = "label10";
        label10.Size = new Size(63, 20);
        label10.TabIndex = 6;
        label10.Text = "词性：";
        // 
        // txtMeaning
        // 
        txtMeaning.Location = new Point(180, 250);
        txtMeaning.Margin = new Padding(5);
        txtMeaning.Multiline = true;
        txtMeaning.Name = "txtMeaning";
        txtMeaning.Size = new Size(500, 100);
        txtMeaning.TabIndex = 7;
        // 
        // label11
        // 
        label11.AutoSize = true;
        label11.Location = new Point(50, 253);
        label11.Margin = new Padding(5, 0, 5, 0);
        label11.Name = "label11";
        label11.Size = new Size(63, 20);
        label11.TabIndex = 8;
        label11.Text = "词义：";
        // 
        // txtExample
        // 
        txtExample.Location = new Point(180, 370);
        txtExample.Margin = new Padding(5);
        txtExample.Multiline = true;
        txtExample.Name = "txtExample";
        txtExample.Size = new Size(500, 100);
        txtExample.TabIndex = 9;
        // 
        // label12
        // 
        label12.AutoSize = true;
        label12.Location = new Point(50, 373);
        label12.Margin = new Padding(5, 0, 5, 0);
        label12.Name = "label12";
        label12.Size = new Size(63, 20);
        label12.TabIndex = 10;
        label12.Text = "例句：";
        // 
        // btnAddOrUpdateWord
        // 
        btnAddOrUpdateWord.Location = new Point(180, 490);
        btnAddOrUpdateWord.Margin = new Padding(5);
        btnAddOrUpdateWord.Name = "btnAddOrUpdateWord";
        btnAddOrUpdateWord.Size = new Size(150, 35);
        btnAddOrUpdateWord.TabIndex = 11;
        btnAddOrUpdateWord.Text = "添加/修改单词";
        btnAddOrUpdateWord.UseVisualStyleBackColor = true;
        btnAddOrUpdateWord.Click += new System.EventHandler(this.btnAddOrUpdateWord_Click);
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
        txtStatus.Margin = new Padding(5);
        txtStatus.Name = "txtStatus";
        txtStatus.ReadOnly = true;
        txtStatus.Size = new Size(1200, 27);
        txtStatus.TabIndex = 2;
        // 
        // rtbResult
        // 
        rtbResult.Dock = DockStyle.Fill;
        rtbResult.Font = new Font("Consolas", 10F);
        rtbResult.Location = new Point(5, 5);
        rtbResult.Name = "rtbResult";
        rtbResult.ReadOnly = true;
        rtbResult.ScrollBars = RichTextBoxScrollBars.Both;
        rtbResult.Size = new Size(1182, 499);
        rtbResult.TabIndex = 0;
        rtbResult.Text = "";
        rtbResult.WordWrap = false;
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(9F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1200, 589);
        Controls.Add(tabControl1);
        Controls.Add(txtStatus);
        Controls.Add(label1);
        Margin = new Padding(5);
        Name = "MainForm";
        Text = "词汇服务测试程序";
        tabControl1.ResumeLayout(false);
        tabPageResult.ResumeLayout(false);
        tabPage2.ResumeLayout(false);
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
    
    private System.Windows.Forms.RichTextBox rtbResult;
    private System.Windows.Forms.TabPage tabPageResult;
    private System.Windows.Forms.ComboBox cmbBookId;
    private System.Windows.Forms.Label label13;
    private System.Windows.Forms.Label label12;
    private System.Windows.Forms.TextBox txtExample;
    private System.Windows.Forms.Label label1;
    private System.Windows.Forms.TextBox txtStatus;
    private System.Windows.Forms.Button btnAddOrUpdateWord;
    private System.Windows.Forms.Label label11;
    private System.Windows.Forms.TextBox txtMeaning;
    private System.Windows.Forms.Label label10;
    private System.Windows.Forms.TextBox txtPartOfSpeech;
    private System.Windows.Forms.Label label9;
    private System.Windows.Forms.TextBox txtPhonetic;
    private System.Windows.Forms.TextBox txtWord;
}