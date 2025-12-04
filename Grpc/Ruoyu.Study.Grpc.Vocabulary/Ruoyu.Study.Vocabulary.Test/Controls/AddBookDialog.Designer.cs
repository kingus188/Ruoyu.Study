namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class AddBookDialog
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
            mainLayout = new TableLayoutPanel();
            bookInfoGroup = new GroupBox();
            bookInfoLayout = new TableLayoutPanel();
            lblBookName = new Label();
            txtBookName = new TextBox();
            lblDescription = new Label();
            txtDescription = new TextBox();
            lblCategory = new Label();
            cmbCategory = new ComboBox();
            lblEducationLevel = new Label();
            cmbEducationLevel = new ComboBox();
            lblGrade = new Label();
            cmbGrade = new ComboBox();
            lblStatus = new Label();
            cmbStatus = new ComboBox();
            buttonPanel = new Panel();
            btnSave = new Button();
            btnCancel = new Button();
            mainLayout.SuspendLayout();
            bookInfoGroup.SuspendLayout();
            bookInfoLayout.SuspendLayout();
            buttonPanel.SuspendLayout();
            SuspendLayout();
            // 
            // mainLayout
            // 
            mainLayout.ColumnCount = 1;
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainLayout.Controls.Add(bookInfoGroup, 0, 0);
            mainLayout.Controls.Add(buttonPanel, 0, 1);
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.Location = new Point(0, 0);
            mainLayout.Margin = new Padding(4);
            mainLayout.Name = "mainLayout";
            mainLayout.Padding = new Padding(26, 24, 26, 24);
            mainLayout.RowCount = 2;
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 71F));
            mainLayout.Size = new Size(622, 425);
            mainLayout.TabIndex = 0;
            // 
            // bookInfoGroup
            // 
            bookInfoGroup.Controls.Add(bookInfoLayout);
            bookInfoGroup.Dock = DockStyle.Fill;
            bookInfoGroup.Font = new Font("Microsoft Sans Serif", 10F, FontStyle.Bold);
            bookInfoGroup.Location = new Point(30, 28);
            bookInfoGroup.Margin = new Padding(4);
            bookInfoGroup.Name = "bookInfoGroup";
            bookInfoGroup.Padding = new Padding(4);
            bookInfoGroup.Size = new Size(562, 298);
            bookInfoGroup.TabIndex = 0;
            bookInfoGroup.TabStop = false;
            bookInfoGroup.Text = "单词本信息";
            // 
            // bookInfoLayout
            // 
            bookInfoLayout.BackColor = Color.White;
            bookInfoLayout.ColumnCount = 2;
            bookInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            bookInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            bookInfoLayout.Controls.Add(lblBookName, 0, 0);
            bookInfoLayout.Controls.Add(txtBookName, 1, 0);
            bookInfoLayout.Controls.Add(lblDescription, 0, 1);
            bookInfoLayout.Controls.Add(txtDescription, 1, 1);
            bookInfoLayout.Controls.Add(lblCategory, 0, 2);
            bookInfoLayout.Controls.Add(cmbCategory, 1, 2);
            bookInfoLayout.Controls.Add(lblEducationLevel, 0, 3);
            bookInfoLayout.Controls.Add(cmbEducationLevel, 1, 3);
            bookInfoLayout.Controls.Add(lblGrade, 0, 4);
            bookInfoLayout.Controls.Add(cmbGrade, 1, 4);
            bookInfoLayout.Controls.Add(lblStatus, 0, 5);
            bookInfoLayout.Controls.Add(cmbStatus, 1, 5);
            bookInfoLayout.Dock = DockStyle.Fill;
            bookInfoLayout.Location = new Point(4, 23);
            bookInfoLayout.Margin = new Padding(4);
            bookInfoLayout.Name = "bookInfoLayout";
            bookInfoLayout.Padding = new Padding(19, 18, 19, 18);
            bookInfoLayout.RowCount = 6;
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.66667F));
            bookInfoLayout.Size = new Size(554, 271);
            bookInfoLayout.TabIndex = 0;
            // 
            // lblBookName
            // 
            lblBookName.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblBookName.AutoSize = true;
            lblBookName.Location = new Point(43, 18);
            lblBookName.Margin = new Padding(0, 0, 13, 0);
            lblBookName.Name = "lblBookName";
            lblBookName.Size = new Size(117, 20);
            lblBookName.TabIndex = 0;
            lblBookName.Text = "单词本名称：";
            lblBookName.TextAlign = ContentAlignment.MiddleRight;
            // 
            // txtBookName
            // 
            txtBookName.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtBookName.Font = new Font("Microsoft Sans Serif", 10F);
            txtBookName.Location = new Point(177, 24);
            txtBookName.Margin = new Padding(4, 6, 4, 6);
            txtBookName.Name = "txtBookName";
            txtBookName.Size = new Size(354, 26);
            txtBookName.TabIndex = 1;
            // 
            // lblDescription
            // 
            lblDescription.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblDescription.AutoSize = true;
            lblDescription.Location = new Point(97, 57);
            lblDescription.Margin = new Padding(0, 0, 13, 0);
            lblDescription.Name = "lblDescription";
            lblDescription.Size = new Size(63, 20);
            lblDescription.TabIndex = 2;
            lblDescription.Text = "描述：";
            lblDescription.TextAlign = ContentAlignment.MiddleRight;
            // 
            // txtDescription
            // 
            txtDescription.Dock = DockStyle.Fill;
            txtDescription.Font = new Font("Microsoft Sans Serif", 10F);
            txtDescription.Location = new Point(177, 63);
            txtDescription.Margin = new Padding(4, 6, 4, 6);
            txtDescription.Multiline = true;
            txtDescription.Name = "txtDescription";
            txtDescription.ScrollBars = ScrollBars.Vertical;
            txtDescription.Size = new Size(354, 27);
            txtDescription.TabIndex = 3;
            // 
            // lblCategory
            // 
            lblCategory.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblCategory.AutoSize = true;
            lblCategory.Location = new Point(97, 96);
            lblCategory.Margin = new Padding(0, 0, 13, 0);
            lblCategory.Name = "lblCategory";
            lblCategory.Size = new Size(63, 20);
            lblCategory.TabIndex = 4;
            lblCategory.Text = "分类：";
            lblCategory.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbCategory
            // 
            cmbCategory.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCategory.Font = new Font("Microsoft Sans Serif", 10F);
            cmbCategory.FormattingEnabled = true;
            cmbCategory.Location = new Point(177, 102);
            cmbCategory.Margin = new Padding(4, 6, 4, 6);
            cmbCategory.Name = "cmbCategory";
            cmbCategory.Size = new Size(354, 28);
            cmbCategory.TabIndex = 5;
            // 
            // lblEducationLevel
            // 
            lblEducationLevel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblEducationLevel.AutoSize = true;
            lblEducationLevel.Location = new Point(61, 135);
            lblEducationLevel.Margin = new Padding(0, 0, 13, 0);
            lblEducationLevel.Name = "lblEducationLevel";
            lblEducationLevel.Size = new Size(99, 20);
            lblEducationLevel.TabIndex = 6;
            lblEducationLevel.Text = "教育阶段：";
            lblEducationLevel.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbEducationLevel
            // 
            cmbEducationLevel.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cmbEducationLevel.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbEducationLevel.Font = new Font("Microsoft Sans Serif", 10F);
            cmbEducationLevel.FormattingEnabled = true;
            cmbEducationLevel.Location = new Point(177, 141);
            cmbEducationLevel.Margin = new Padding(4, 6, 4, 6);
            cmbEducationLevel.Name = "cmbEducationLevel";
            cmbEducationLevel.Size = new Size(354, 28);
            cmbEducationLevel.TabIndex = 7;
            cmbEducationLevel.SelectedIndexChanged += CmbEducationLevel_SelectedIndexChanged;
            // 
            // lblGrade
            // 
            lblGrade.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblGrade.AutoSize = true;
            lblGrade.Location = new Point(97, 174);
            lblGrade.Margin = new Padding(0, 0, 13, 0);
            lblGrade.Name = "lblGrade";
            lblGrade.Size = new Size(63, 20);
            lblGrade.TabIndex = 8;
            lblGrade.Text = "年级：";
            lblGrade.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbGrade
            // 
            cmbGrade.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cmbGrade.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbGrade.Font = new Font("Microsoft Sans Serif", 10F);
            cmbGrade.FormattingEnabled = true;
            cmbGrade.Location = new Point(177, 180);
            cmbGrade.Margin = new Padding(4, 6, 4, 6);
            cmbGrade.Name = "cmbGrade";
            cmbGrade.Size = new Size(354, 28);
            cmbGrade.TabIndex = 9;
            // 
            // lblStatus
            // 
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(97, 213);
            lblStatus.Margin = new Padding(0, 0, 13, 0);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(63, 20);
            lblStatus.TabIndex = 10;
            lblStatus.Text = "状态：";
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbStatus
            // 
            cmbStatus.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.Font = new Font("Microsoft Sans Serif", 10F);
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Location = new Point(177, 219);
            cmbStatus.Margin = new Padding(4, 6, 4, 6);
            cmbStatus.Name = "cmbStatus";
            cmbStatus.Size = new Size(354, 28);
            cmbStatus.TabIndex = 11;
            // 
            // buttonPanel
            // 
            buttonPanel.Controls.Add(btnSave);
            buttonPanel.Controls.Add(btnCancel);
            buttonPanel.Dock = DockStyle.Fill;
            buttonPanel.Location = new Point(30, 334);
            buttonPanel.Margin = new Padding(4);
            buttonPanel.Name = "buttonPanel";
            buttonPanel.Padding = new Padding(0, 12, 0, 0);
            buttonPanel.Size = new Size(562, 63);
            buttonPanel.TabIndex = 1;
            // 
            // btnSave
            // 
            btnSave.BackColor = Color.FromArgb(0, 123, 255);
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.Font = new Font("Microsoft Sans Serif", 10F, FontStyle.Bold);
            btnSave.ForeColor = Color.White;
            btnSave.Location = new Point(332, 12);
            btnSave.Margin = new Padding(4);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(103, 41);
            btnSave.TabIndex = 0;
            btnSave.Text = "保存";
            btnSave.UseVisualStyleBackColor = false;
            btnSave.Click += BtnSave_Click;
            // 
            // btnCancel
            // 
            btnCancel.BackColor = Color.FromArgb(108, 117, 125);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.Font = new Font("Microsoft Sans Serif", 10F, FontStyle.Bold);
            btnCancel.ForeColor = Color.White;
            btnCancel.Location = new Point(442, 12);
            btnCancel.Margin = new Padding(4);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(103, 41);
            btnCancel.TabIndex = 1;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = false;
            btnCancel.Click += BtnCancel_Click;
            // 
            // AddBookDialog
            // 
            AutoScaleDimensions = new SizeF(9F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(622, 425);
            Controls.Add(mainLayout);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            Margin = new Padding(4);
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "AddBookDialog";
            StartPosition = FormStartPosition.CenterParent;
            Text = "新增单词本";
            mainLayout.ResumeLayout(false);
            bookInfoGroup.ResumeLayout(false);
            bookInfoLayout.ResumeLayout(false);
            bookInfoLayout.PerformLayout();
            buttonPanel.ResumeLayout(false);
            ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel mainLayout;
        private System.Windows.Forms.GroupBox bookInfoGroup;
        private System.Windows.Forms.TableLayoutPanel bookInfoLayout;
        private System.Windows.Forms.Label lblBookName;
        private System.Windows.Forms.TextBox txtBookName;
        private System.Windows.Forms.Label lblDescription;
        private System.Windows.Forms.TextBox txtDescription;
        private System.Windows.Forms.Label lblCategory;
        private System.Windows.Forms.ComboBox cmbCategory;
        private System.Windows.Forms.Label lblEducationLevel;
        private System.Windows.Forms.ComboBox cmbEducationLevel;
        private System.Windows.Forms.Label lblGrade;
        private System.Windows.Forms.ComboBox cmbGrade;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.ComboBox cmbStatus;
        private System.Windows.Forms.Panel buttonPanel;
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.Button btnCancel;
    }
}