namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    partial class VocabularyBookManagerMainControl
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
            tableLayoutPanel = new System.Windows.Forms.TableLayoutPanel();
            bookOperationControl = new Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookOperationControl();
            bookListControl = new Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookListTableControl();
            bookDetailControl = new Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookDetailTableControl();
            tableLayoutPanel.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel
            // 
            tableLayoutPanel.ColumnCount = 1;
            tableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel.Controls.Add(bookOperationControl, 0, 0);
            tableLayoutPanel.Controls.Add(bookListControl, 0, 1);
            tableLayoutPanel.Controls.Add(bookDetailControl, 0, 2);
            tableLayoutPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel.Location = new System.Drawing.Point(0, 0);
            tableLayoutPanel.Name = "tableLayoutPanel";
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 120F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel.Size = new System.Drawing.Size(800, 600);
            tableLayoutPanel.TabIndex = 0;
            // 
            // bookOperationControl
            // 
            bookOperationControl.Dock = System.Windows.Forms.DockStyle.Fill;
            bookOperationControl.Location = new System.Drawing.Point(3, 3);
            bookOperationControl.Name = "bookOperationControl";
            bookOperationControl.Size = new System.Drawing.Size(794, 114);
            bookOperationControl.TabIndex = 0;
            // 
            // bookListControl
            // 
            bookListControl.Dock = System.Windows.Forms.DockStyle.Fill;
            bookListControl.Location = new System.Drawing.Point(3, 123);
            bookListControl.Name = "bookListControl";
            bookListControl.Size = new System.Drawing.Size(794, 237);
            bookListControl.TabIndex = 1;
            // 
            // bookDetailControl
            // 
            bookDetailControl.Dock = System.Windows.Forms.DockStyle.Fill;
            bookDetailControl.Location = new System.Drawing.Point(3, 366);
            bookDetailControl.Name = "bookDetailControl";
            bookDetailControl.Size = new System.Drawing.Size(794, 231);
            bookDetailControl.TabIndex = 2;
            // 
            // VocabularyBookManagerMainControl
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(9F, 20F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel);
            Name = "VocabularyBookManagerMainControl";
            Size = new System.Drawing.Size(800, 600);
            tableLayoutPanel.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel;
        private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookOperationControl bookOperationControl;
        private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookListTableControl bookListControl;
        private Ruoyu.Study.Vocabulary.Test.Controls.VocabularyBookDetailTableControl bookDetailControl;
    }
}