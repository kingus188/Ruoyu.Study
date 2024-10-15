namespace Ruoyu.Client.Study.AdminTool.Controls
{
    partial class UclMistake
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
            pal_Bottom = new Panel();
            btn_Add = new Button();
            btn_Next = new Button();
            cbx_Subject = new ComboBox();
            dgv_Mistake = new DataGridView();
            splitContainer1 = new SplitContainer();
            uclStuList1 = new Manage.Controls.UclStuList();
            btn_Show = new Button();
            pal_Bottom.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgv_Mistake).BeginInit();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            SuspendLayout();
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Show);
            pal_Bottom.Controls.Add(btn_Add);
            pal_Bottom.Controls.Add(btn_Next);
            pal_Bottom.Controls.Add(cbx_Subject);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 735);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(1044, 92);
            pal_Bottom.TabIndex = 0;
            // 
            // btn_Add
            // 
            btn_Add.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btn_Add.Location = new Point(864, 24);
            btn_Add.Name = "btn_Add";
            btn_Add.Size = new Size(150, 46);
            btn_Add.TabIndex = 2;
            btn_Add.Text = "Add";
            btn_Add.UseVisualStyleBackColor = true;
            btn_Add.Click += btn_Add_Click;
            // 
            // btn_Next
            // 
            btn_Next.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btn_Next.Location = new Point(453, 24);
            btn_Next.Name = "btn_Next";
            btn_Next.Size = new Size(150, 46);
            btn_Next.TabIndex = 1;
            btn_Next.Text = "QueryNext";
            btn_Next.UseVisualStyleBackColor = true;
            btn_Next.Click += btn_Next_Click;
            // 
            // cbx_Subject
            // 
            cbx_Subject.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            cbx_Subject.FormattingEnabled = true;
            cbx_Subject.Items.AddRange(new object[] { "None", "数学" });
            cbx_Subject.Location = new Point(196, 29);
            cbx_Subject.Name = "cbx_Subject";
            cbx_Subject.Size = new Size(242, 39);
            cbx_Subject.TabIndex = 0;
            // 
            // dgv_Mistake
            // 
            dgv_Mistake.AllowUserToAddRows = false;
            dgv_Mistake.AllowUserToDeleteRows = false;
            dgv_Mistake.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgv_Mistake.Dock = DockStyle.Fill;
            dgv_Mistake.Location = new Point(0, 0);
            dgv_Mistake.MultiSelect = false;
            dgv_Mistake.Name = "dgv_Mistake";
            dgv_Mistake.ReadOnly = true;
            dgv_Mistake.RowHeadersWidth = 82;
            dgv_Mistake.RowTemplate.Height = 40;
            dgv_Mistake.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv_Mistake.ShowEditingIcon = false;
            dgv_Mistake.Size = new Size(1044, 735);
            dgv_Mistake.TabIndex = 1;
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 0);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(uclStuList1);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(dgv_Mistake);
            splitContainer1.Panel2.Controls.Add(pal_Bottom);
            splitContainer1.Size = new Size(1371, 827);
            splitContainer1.SplitterDistance = 323;
            splitContainer1.TabIndex = 2;
            // 
            // uclStuList1
            // 
            uclStuList1.Dock = DockStyle.Fill;
            uclStuList1.Location = new Point(0, 0);
            uclStuList1.Margin = new Padding(6, 5, 6, 5);
            uclStuList1.Name = "uclStuList1";
            uclStuList1.Size = new Size(323, 827);
            uclStuList1.TabIndex = 0;
            // 
            // btn_Show
            // 
            btn_Show.Location = new Point(697, 24);
            btn_Show.Name = "btn_Show";
            btn_Show.Size = new Size(150, 46);
            btn_Show.TabIndex = 3;
            btn_Show.Text = "Show";
            btn_Show.UseVisualStyleBackColor = true;
            btn_Show.Click += btn_Show_Click;
            // 
            // UclMistake
            // 
            AutoScaleDimensions = new SizeF(14F, 31F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(splitContainer1);
            Name = "UclMistake";
            Size = new Size(1371, 827);
            pal_Bottom.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgv_Mistake).EndInit();
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pal_Bottom;
        private Button btn_Add;
        private Button btn_Next;
        private ComboBox cbx_Subject;
        private DataGridView dgv_Mistake;
        private SplitContainer splitContainer1;
        private Manage.Controls.UclStuList uclStuList1;
        private Button btn_Show;
    }
}
