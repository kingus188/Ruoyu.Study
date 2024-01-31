namespace Ruoyu.Client.Study.AdminTool.Controls
{
    partial class UclPerformance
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
            DataGridViewCellStyle dataGridViewCellStyle4 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle5 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle6 = new DataGridViewCellStyle();
            splitContainer1 = new SplitContainer();
            uclStudentList = new Manage.Controls.UclStudentList();
            dgv_PerformanceList = new DataGridView();
            pal_Top = new Panel();
            txt_StudentName = new TextBox();
            txt_StudentId = new TextBox();
            pal_Bottom = new Panel();
            txt_Time = new TextBox();
            cbx_Style = new ComboBox();
            cbx_Correct = new ComboBox();
            cbx_Subject = new ComboBox();
            dtp_Date = new DateTimePicker();
            btn_Add = new Button();
            btn_Refresh = new Button();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgv_PerformanceList).BeginInit();
            pal_Top.SuspendLayout();
            pal_Bottom.SuspendLayout();
            SuspendLayout();
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 0);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(uclStudentList);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(dgv_PerformanceList);
            splitContainer1.Panel2.Controls.Add(pal_Top);
            splitContainer1.Panel2.Controls.Add(pal_Bottom);
            splitContainer1.Size = new Size(750, 420);
            splitContainer1.SplitterDistance = 130;
            splitContainer1.TabIndex = 0;
            // 
            // uclStudentList
            // 
            uclStudentList.Dock = DockStyle.Fill;
            uclStudentList.Location = new Point(0, 0);
            uclStudentList.Name = "uclStudentList";
            uclStudentList.Size = new Size(130, 420);
            uclStudentList.TabIndex = 0;
            // 
            // dgv_PerformanceList
            // 
            dgv_PerformanceList.AllowUserToAddRows = false;
            dgv_PerformanceList.AllowUserToDeleteRows = false;
            dgv_PerformanceList.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            dataGridViewCellStyle4.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle4.BackColor = SystemColors.Control;
            dataGridViewCellStyle4.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle4.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle4.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle4.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle4.WrapMode = DataGridViewTriState.True;
            dgv_PerformanceList.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle4;
            dgv_PerformanceList.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridViewCellStyle5.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle5.BackColor = SystemColors.Window;
            dataGridViewCellStyle5.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle5.ForeColor = SystemColors.ControlText;
            dataGridViewCellStyle5.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle5.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle5.WrapMode = DataGridViewTriState.False;
            dgv_PerformanceList.DefaultCellStyle = dataGridViewCellStyle5;
            dgv_PerformanceList.Dock = DockStyle.Fill;
            dgv_PerformanceList.Location = new Point(0, 50);
            dgv_PerformanceList.Name = "dgv_PerformanceList";
            dgv_PerformanceList.ReadOnly = true;
            dataGridViewCellStyle6.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle6.BackColor = SystemColors.Control;
            dataGridViewCellStyle6.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle6.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle6.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle6.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle6.WrapMode = DataGridViewTriState.True;
            dgv_PerformanceList.RowHeadersDefaultCellStyle = dataGridViewCellStyle6;
            dgv_PerformanceList.RowHeadersWidth = 62;
            dgv_PerformanceList.RowTemplate.Height = 25;
            dgv_PerformanceList.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv_PerformanceList.Size = new Size(616, 270);
            dgv_PerformanceList.TabIndex = 7;
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(txt_StudentName);
            pal_Top.Controls.Add(txt_StudentId);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(616, 50);
            pal_Top.TabIndex = 6;
            // 
            // txt_StudentName
            // 
            txt_StudentName.Location = new Point(177, 15);
            txt_StudentName.Name = "txt_StudentName";
            txt_StudentName.ReadOnly = true;
            txt_StudentName.Size = new Size(156, 23);
            txt_StudentName.TabIndex = 1;
            // 
            // txt_StudentId
            // 
            txt_StudentId.Location = new Point(15, 15);
            txt_StudentId.Name = "txt_StudentId";
            txt_StudentId.ReadOnly = true;
            txt_StudentId.Size = new Size(156, 23);
            txt_StudentId.TabIndex = 0;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(txt_Time);
            pal_Bottom.Controls.Add(cbx_Style);
            pal_Bottom.Controls.Add(cbx_Correct);
            pal_Bottom.Controls.Add(cbx_Subject);
            pal_Bottom.Controls.Add(dtp_Date);
            pal_Bottom.Controls.Add(btn_Add);
            pal_Bottom.Controls.Add(btn_Refresh);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 320);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(616, 100);
            pal_Bottom.TabIndex = 4;
            // 
            // txt_Time
            // 
            txt_Time.Location = new Point(187, 65);
            txt_Time.Name = "txt_Time";
            txt_Time.Size = new Size(120, 23);
            txt_Time.TabIndex = 11;
            txt_Time.Text = "00:00.00";
            // 
            // cbx_Style
            // 
            cbx_Style.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_Style.FormattingEnabled = true;
            cbx_Style.Items.AddRange(new object[] { "Butterfly", "Backstroke", "Breaststroke", "Freestyle" });
            cbx_Style.Location = new Point(82, 65);
            cbx_Style.Name = "cbx_Style";
            cbx_Style.Size = new Size(99, 25);
            cbx_Style.TabIndex = 10;
            // 
            // cbx_Correct
            // 
            cbx_Correct.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_Correct.FormattingEnabled = true;
            cbx_Correct.Items.AddRange(new object[] { "错误", "正确" });
            cbx_Correct.Location = new Point(15, 65);
            cbx_Correct.Name = "cbx_Correct";
            cbx_Correct.Size = new Size(61, 25);
            cbx_Correct.TabIndex = 9;
            // 
            // cbx_Subject
            // 
            cbx_Subject.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_Subject.FormattingEnabled = true;
            cbx_Subject.Items.AddRange(new object[] { "None", "Math" });
            cbx_Subject.Location = new Point(142, 15);
            cbx_Subject.Name = "cbx_Subject";
            cbx_Subject.Size = new Size(121, 25);
            cbx_Subject.TabIndex = 8;
            // 
            // dtp_Date
            // 
            dtp_Date.Location = new Point(15, 15);
            dtp_Date.Margin = new Padding(2);
            dtp_Date.MaxDate = new DateTime(2100, 12, 31, 0, 0, 0, 0);
            dtp_Date.MinDate = new DateTime(1900, 1, 1, 0, 0, 0, 0);
            dtp_Date.Name = "dtp_Date";
            dtp_Date.Size = new Size(122, 23);
            dtp_Date.TabIndex = 4;
            dtp_Date.Value = new DateTime(1983, 1, 1, 0, 1, 0, 0);
            // 
            // btn_Add
            // 
            btn_Add.Location = new Point(313, 65);
            btn_Add.Name = "btn_Add";
            btn_Add.Size = new Size(75, 23);
            btn_Add.TabIndex = 6;
            btn_Add.Text = "Add";
            btn_Add.UseVisualStyleBackColor = true;
            btn_Add.Click += btn_Add_Click;
            // 
            // btn_Refresh
            // 
            btn_Refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btn_Refresh.Location = new Point(526, 65);
            btn_Refresh.Name = "btn_Refresh";
            btn_Refresh.Size = new Size(75, 23);
            btn_Refresh.TabIndex = 3;
            btn_Refresh.Text = "Refresh";
            btn_Refresh.UseVisualStyleBackColor = true;
            btn_Refresh.Click += btn_Refresh_Click;
            // 
            // UclPerformance
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(splitContainer1);
            Name = "UclPerformance";
            Size = new Size(750, 420);
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgv_PerformanceList).EndInit();
            pal_Top.ResumeLayout(false);
            pal_Top.PerformLayout();
            pal_Bottom.ResumeLayout(false);
            pal_Bottom.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private SplitContainer splitContainer1;
        private Manage.Controls.UclStudentList uclStudentList;
        private Panel pal_Bottom;
        private DateTimePicker dtp_Date;
        private Button btn_Add;
        private Button btn_Refresh;
        private Panel pal_Top;
        private TextBox txt_StudentName;
        private TextBox txt_StudentId;
        private DataGridView dgv_PerformanceList;
        private ComboBox cbx_Subject;
        private ComboBox cbx_Correct;
        private ComboBox cbx_Style;
        private TextBox txt_Time;
    }
}
