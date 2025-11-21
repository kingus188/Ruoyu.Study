namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class VocabularyBookDetailControl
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
            labelTitle = new Label();
            tableLayoutPanel2 = new TableLayoutPanel();
            labelId = new Label();
            labelName = new Label();
            labelDescription = new Label();
            labelCreatedTime = new Label();
            labelUpdatedTime = new Label();
            txtId = new TextBox();
            txtName = new TextBox();
            txtDescription = new TextBox();
            txtCreatedTime = new TextBox();
            txtUpdatedTime = new TextBox();
            tableLayoutPanel1.SuspendLayout();
            tableLayoutPanel2.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.Controls.Add(labelTitle, 0, 0);
            tableLayoutPanel1.Controls.Add(tableLayoutPanel2, 0, 1);
            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Location = new Point(0, 0);
            tableLayoutPanel1.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 2;
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.Size = new Size(622, 378);
            tableLayoutPanel1.TabIndex = 0;
            // 
            // labelTitle
            // 
            labelTitle.AutoSize = true;
            labelTitle.Dock = DockStyle.Fill;
            labelTitle.Font = new Font("Microsoft Sans Serif", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            labelTitle.Location = new Point(2, 0);
            labelTitle.Margin = new Padding(2, 0, 2, 0);
            labelTitle.Name = "labelTitle";
            labelTitle.Size = new Size(618, 28);
            labelTitle.TabIndex = 0;
            labelTitle.Text = "单词本详情";
            labelTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // tableLayoutPanel2
            // 
            tableLayoutPanel2.ColumnCount = 2;
            tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel2.Controls.Add(labelId, 0, 0);
            tableLayoutPanel2.Controls.Add(labelName, 0, 1);
            tableLayoutPanel2.Controls.Add(labelDescription, 0, 2);
            tableLayoutPanel2.Controls.Add(labelCreatedTime, 0, 3);
            tableLayoutPanel2.Controls.Add(labelUpdatedTime, 0, 4);
            tableLayoutPanel2.Controls.Add(txtId, 1, 0);
            tableLayoutPanel2.Controls.Add(txtName, 1, 1);
            tableLayoutPanel2.Controls.Add(txtDescription, 1, 2);
            tableLayoutPanel2.Controls.Add(txtCreatedTime, 1, 3);
            tableLayoutPanel2.Controls.Add(txtUpdatedTime, 1, 4);
            tableLayoutPanel2.Dock = DockStyle.Fill;
            tableLayoutPanel2.Location = new Point(2, 31);
            tableLayoutPanel2.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanel2.Name = "tableLayoutPanel2";
            tableLayoutPanel2.RowCount = 5;
            tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 94F));
            tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            tableLayoutPanel2.Size = new Size(618, 344);
            tableLayoutPanel2.TabIndex = 1;
            // 
            // labelId
            // 
            labelId.AutoSize = true;
            labelId.Dock = DockStyle.Fill;
            labelId.Location = new Point(2, 0);
            labelId.Margin = new Padding(2, 0, 2, 0);
            labelId.Name = "labelId";
            labelId.Size = new Size(74, 38);
            labelId.TabIndex = 0;
            labelId.Text = "ID:";
            labelId.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // labelName
            // 
            labelName.AutoSize = true;
            labelName.Dock = DockStyle.Fill;
            labelName.Location = new Point(2, 38);
            labelName.Margin = new Padding(2, 0, 2, 0);
            labelName.Name = "labelName";
            labelName.Size = new Size(74, 38);
            labelName.TabIndex = 1;
            labelName.Text = "名称:";
            labelName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // labelDescription
            // 
            labelDescription.AutoSize = true;
            labelDescription.Dock = DockStyle.Fill;
            labelDescription.Location = new Point(2, 76);
            labelDescription.Margin = new Padding(2, 0, 2, 0);
            labelDescription.Name = "labelDescription";
            labelDescription.Size = new Size(74, 94);
            labelDescription.TabIndex = 2;
            labelDescription.Text = "描述:";
            // 
            // labelCreatedTime
            // 
            labelCreatedTime.AutoSize = true;
            labelCreatedTime.Dock = DockStyle.Fill;
            labelCreatedTime.Location = new Point(2, 170);
            labelCreatedTime.Margin = new Padding(2, 0, 2, 0);
            labelCreatedTime.Name = "labelCreatedTime";
            labelCreatedTime.Size = new Size(74, 38);
            labelCreatedTime.TabIndex = 3;
            labelCreatedTime.Text = "创建时间:";
            labelCreatedTime.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // labelUpdatedTime
            // 
            labelUpdatedTime.AutoSize = true;
            labelUpdatedTime.Dock = DockStyle.Fill;
            labelUpdatedTime.Location = new Point(2, 208);
            labelUpdatedTime.Margin = new Padding(2, 0, 2, 0);
            labelUpdatedTime.Name = "labelUpdatedTime";
            labelUpdatedTime.Size = new Size(74, 136);
            labelUpdatedTime.TabIndex = 4;
            labelUpdatedTime.Text = "更新时间:";
            labelUpdatedTime.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtId
            // 
            txtId.Dock = DockStyle.Fill;
            txtId.Location = new Point(80, 3);
            txtId.Margin = new Padding(2, 3, 2, 3);
            txtId.Name = "txtId";
            txtId.ReadOnly = true;
            txtId.Size = new Size(536, 23);
            txtId.TabIndex = 5;
            // 
            // txtName
            // 
            txtName.Dock = DockStyle.Fill;
            txtName.Location = new Point(80, 41);
            txtName.Margin = new Padding(2, 3, 2, 3);
            txtName.Name = "txtName";
            txtName.ReadOnly = true;
            txtName.Size = new Size(536, 23);
            txtName.TabIndex = 6;
            // 
            // txtDescription
            // 
            txtDescription.Dock = DockStyle.Fill;
            txtDescription.Location = new Point(80, 79);
            txtDescription.Margin = new Padding(2, 3, 2, 3);
            txtDescription.Multiline = true;
            txtDescription.Name = "txtDescription";
            txtDescription.ReadOnly = true;
            txtDescription.Size = new Size(536, 88);
            txtDescription.TabIndex = 7;
            // 
            // txtCreatedTime
            // 
            txtCreatedTime.Dock = DockStyle.Fill;
            txtCreatedTime.Location = new Point(80, 173);
            txtCreatedTime.Margin = new Padding(2, 3, 2, 3);
            txtCreatedTime.Name = "txtCreatedTime";
            txtCreatedTime.ReadOnly = true;
            txtCreatedTime.Size = new Size(536, 23);
            txtCreatedTime.TabIndex = 8;
            // 
            // txtUpdatedTime
            // 
            txtUpdatedTime.Dock = DockStyle.Fill;
            txtUpdatedTime.Location = new Point(80, 211);
            txtUpdatedTime.Margin = new Padding(2, 3, 2, 3);
            txtUpdatedTime.Name = "txtUpdatedTime";
            txtUpdatedTime.ReadOnly = true;
            txtUpdatedTime.Size = new Size(536, 23);
            txtUpdatedTime.TabIndex = 9;
            // 
            // VocabularyBookDetailControl
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel1);
            Margin = new Padding(2, 3, 2, 3);
            Name = "VocabularyBookDetailControl";
            Size = new Size(622, 378);
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            tableLayoutPanel2.ResumeLayout(false);
            tableLayoutPanel2.PerformLayout();
            ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.Label labelTitle;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel2;
        private System.Windows.Forms.Label labelId;
        private System.Windows.Forms.Label labelName;
        private System.Windows.Forms.Label labelDescription;
        private System.Windows.Forms.Label labelCreatedTime;
        private System.Windows.Forms.Label labelUpdatedTime;
        private System.Windows.Forms.TextBox txtId;
        private System.Windows.Forms.TextBox txtName;
        private System.Windows.Forms.TextBox txtDescription;
        private System.Windows.Forms.TextBox txtCreatedTime;
        private System.Windows.Forms.TextBox txtUpdatedTime;
    }
}