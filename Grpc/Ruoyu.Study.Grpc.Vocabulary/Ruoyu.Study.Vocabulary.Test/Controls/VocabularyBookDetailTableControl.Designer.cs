namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class VocabularyBookDetailTableControl
    {
        /// <summary>
        /// Required designer variable.
        /// <summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// <summary>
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
        /// <summary>
        private void InitializeComponent()
        {
            tableLayoutPanel = new TableLayoutPanel();
            label1 = new Label();
            txtId = new TextBox();
            label2 = new Label();
            txtBookName = new TextBox();
            label3 = new Label();
            txtDescription = new TextBox();
            label4 = new Label();
            txtCreatedTime = new TextBox();
            label5 = new Label();
            txtUpdatedTime = new TextBox();
            tableLayoutPanel.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel
            // 
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel.Controls.Add(label1, 0, 0);
            tableLayoutPanel.Controls.Add(txtId, 1, 0);
            tableLayoutPanel.Controls.Add(label2, 0, 1);
            tableLayoutPanel.Controls.Add(txtBookName, 1, 1);
            tableLayoutPanel.Controls.Add(label3, 0, 2);
            tableLayoutPanel.Controls.Add(txtDescription, 1, 2);
            tableLayoutPanel.Controls.Add(label4, 0, 3);
            tableLayoutPanel.Controls.Add(txtCreatedTime, 1, 3);
            tableLayoutPanel.Controls.Add(label5, 0, 4);
            tableLayoutPanel.Controls.Add(txtUpdatedTime, 1, 4);
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.Location = new Point(0, 0);
            tableLayoutPanel.Margin = new Padding(2, 3, 2, 3);
            tableLayoutPanel.Name = "tableLayoutPanel";
            tableLayoutPanel.RowCount = 5;
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            tableLayoutPanel.Size = new Size(622, 382);
            tableLayoutPanel.TabIndex = 0;
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Left;
            label1.AutoSize = true;
            label1.Location = new Point(2, 8);
            label1.Margin = new Padding(2, 0, 2, 0);
            label1.Name = "label1";
            label1.Size = new Size(21, 17);
            label1.TabIndex = 0;
            label1.Text = "ID";
            // 
            // txtId
            // 
            txtId.Dock = DockStyle.Fill;
            txtId.Location = new Point(80, 3);
            txtId.Margin = new Padding(2, 3, 2, 3);
            txtId.Name = "txtId";
            txtId.ReadOnly = true;
            txtId.Size = new Size(540, 23);
            txtId.TabIndex = 1;
            // 
            // label2
            // 
            label2.Anchor = AnchorStyles.Left;
            label2.AutoSize = true;
            label2.Location = new Point(2, 42);
            label2.Margin = new Padding(2, 0, 2, 0);
            label2.Name = "label2";
            label2.Size = new Size(32, 17);
            label2.TabIndex = 2;
            label2.Text = "名称";
            // 
            // txtBookName
            // 
            txtBookName.Dock = DockStyle.Fill;
            txtBookName.Location = new Point(80, 37);
            txtBookName.Margin = new Padding(2, 3, 2, 3);
            txtBookName.Name = "txtBookName";
            txtBookName.Size = new Size(540, 23);
            txtBookName.TabIndex = 3;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(2, 68);
            label3.Margin = new Padding(2, 0, 2, 0);
            label3.Name = "label3";
            label3.Size = new Size(32, 17);
            label3.TabIndex = 4;
            label3.Text = "描述";
            // 
            // txtDescription
            // 
            txtDescription.Dock = DockStyle.Fill;
            txtDescription.Location = new Point(80, 71);
            txtDescription.Margin = new Padding(2, 3, 2, 3);
            txtDescription.Multiline = true;
            txtDescription.Name = "txtDescription";
            txtDescription.Size = new Size(540, 240);
            txtDescription.TabIndex = 5;
            // 
            // label4
            // 
            label4.Anchor = AnchorStyles.Left;
            label4.AutoSize = true;
            label4.Location = new Point(2, 322);
            label4.Margin = new Padding(2, 0, 2, 0);
            label4.Name = "label4";
            label4.Size = new Size(56, 17);
            label4.TabIndex = 6;
            label4.Text = "创建时间";
            // 
            // txtCreatedTime
            // 
            txtCreatedTime.Dock = DockStyle.Fill;
            txtCreatedTime.Location = new Point(80, 317);
            txtCreatedTime.Margin = new Padding(2, 3, 2, 3);
            txtCreatedTime.Name = "txtCreatedTime";
            txtCreatedTime.ReadOnly = true;
            txtCreatedTime.Size = new Size(540, 23);
            txtCreatedTime.TabIndex = 7;
            // 
            // label5
            // 
            label5.Anchor = AnchorStyles.Left;
            label5.AutoSize = true;
            label5.Location = new Point(2, 356);
            label5.Margin = new Padding(2, 0, 2, 0);
            label5.Name = "label5";
            label5.Size = new Size(56, 17);
            label5.TabIndex = 8;
            label5.Text = "更新时间";
            // 
            // txtUpdatedTime
            // 
            txtUpdatedTime.Dock = DockStyle.Fill;
            txtUpdatedTime.Location = new Point(80, 351);
            txtUpdatedTime.Margin = new Padding(2, 3, 2, 3);
            txtUpdatedTime.Name = "txtUpdatedTime";
            txtUpdatedTime.ReadOnly = true;
            txtUpdatedTime.Size = new Size(540, 23);
            txtUpdatedTime.TabIndex = 9;
            // 
            // VocabularyBookDetailTableControl
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel);
            Margin = new Padding(2, 3, 2, 3);
            Name = "VocabularyBookDetailTableControl";
            Size = new Size(622, 382);
            tableLayoutPanel.ResumeLayout(false);
            tableLayoutPanel.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox txtId;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.TextBox txtBookName;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.TextBox txtDescription;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox txtCreatedTime;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.TextBox txtUpdatedTime;
    }
}