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
            DataGridViewCellStyle dataGridViewCellStyle7 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle8 = new DataGridViewCellStyle();
            DataGridViewCellStyle dataGridViewCellStyle9 = new DataGridViewCellStyle();
            splitContainer1 = new SplitContainer();
            uclStudentList = new Manage.Controls.UclStudentList();
            dgv_PerformanceList = new DataGridView();
            pal_Top = new Panel();
            txt_StudentName = new TextBox();
            txt_StudentId = new TextBox();
            cbx_Subject = new ComboBox();
            btn_Refresh = new Button();
            pal_Bottom = new Panel();
            btn_Delete = new Button();
            btn_Update = new Button();
            btn_ShowImage = new Button();
            txt_ImagePath = new TextBox();
            btn_OpenImage = new Button();
            cbx_Correct = new CheckBox();
            txt_QuestionId = new TextBox();
            dtp_Date = new DateTimePicker();
            btn_Add = new Button();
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
            splitContainer1.Margin = new Padding(5, 4, 5, 4);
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
            splitContainer1.Size = new Size(1179, 593);
            splitContainer1.SplitterDistance = 204;
            splitContainer1.SplitterWidth = 6;
            splitContainer1.TabIndex = 0;
            // 
            // uclStudentList
            // 
            uclStudentList.Dock = DockStyle.Fill;
            uclStudentList.Location = new Point(0, 0);
            uclStudentList.Margin = new Padding(8, 6, 8, 6);
            uclStudentList.Name = "uclStudentList";
            uclStudentList.Size = new Size(204, 593);
            uclStudentList.TabIndex = 0;
            // 
            // dgv_PerformanceList
            // 
            dgv_PerformanceList.AllowUserToAddRows = false;
            dgv_PerformanceList.AllowUserToDeleteRows = false;
            dgv_PerformanceList.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            dataGridViewCellStyle7.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle7.BackColor = SystemColors.Control;
            dataGridViewCellStyle7.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle7.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle7.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle7.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle7.WrapMode = DataGridViewTriState.True;
            dgv_PerformanceList.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle7;
            dgv_PerformanceList.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridViewCellStyle8.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle8.BackColor = SystemColors.Window;
            dataGridViewCellStyle8.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle8.ForeColor = SystemColors.ControlText;
            dataGridViewCellStyle8.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle8.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle8.WrapMode = DataGridViewTriState.False;
            dgv_PerformanceList.DefaultCellStyle = dataGridViewCellStyle8;
            dgv_PerformanceList.Dock = DockStyle.Fill;
            dgv_PerformanceList.Location = new Point(0, 71);
            dgv_PerformanceList.Margin = new Padding(5, 4, 5, 4);
            dgv_PerformanceList.Name = "dgv_PerformanceList";
            dgv_PerformanceList.ReadOnly = true;
            dataGridViewCellStyle9.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle9.BackColor = SystemColors.Control;
            dataGridViewCellStyle9.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            dataGridViewCellStyle9.ForeColor = SystemColors.WindowText;
            dataGridViewCellStyle9.SelectionBackColor = SystemColors.Highlight;
            dataGridViewCellStyle9.SelectionForeColor = SystemColors.HighlightText;
            dataGridViewCellStyle9.WrapMode = DataGridViewTriState.True;
            dgv_PerformanceList.RowHeadersDefaultCellStyle = dataGridViewCellStyle9;
            dgv_PerformanceList.RowHeadersWidth = 62;
            dgv_PerformanceList.RowTemplate.Height = 25;
            dgv_PerformanceList.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv_PerformanceList.Size = new Size(969, 381);
            dgv_PerformanceList.TabIndex = 7;
            // 
            // pal_Top
            // 
            pal_Top.Controls.Add(txt_StudentName);
            pal_Top.Controls.Add(txt_StudentId);
            pal_Top.Controls.Add(cbx_Subject);
            pal_Top.Controls.Add(btn_Refresh);
            pal_Top.Dock = DockStyle.Top;
            pal_Top.Location = new Point(0, 0);
            pal_Top.Margin = new Padding(5, 4, 5, 4);
            pal_Top.Name = "pal_Top";
            pal_Top.Size = new Size(969, 71);
            pal_Top.TabIndex = 6;
            // 
            // txt_StudentName
            // 
            txt_StudentName.Location = new Point(278, 21);
            txt_StudentName.Margin = new Padding(5, 4, 5, 4);
            txt_StudentName.Name = "txt_StudentName";
            txt_StudentName.ReadOnly = true;
            txt_StudentName.Size = new Size(243, 30);
            txt_StudentName.TabIndex = 1;
            // 
            // txt_StudentId
            // 
            txt_StudentId.Location = new Point(24, 21);
            txt_StudentId.Margin = new Padding(5, 4, 5, 4);
            txt_StudentId.Name = "txt_StudentId";
            txt_StudentId.ReadOnly = true;
            txt_StudentId.Size = new Size(243, 30);
            txt_StudentId.TabIndex = 0;
            // 
            // cbx_Subject
            // 
            cbx_Subject.DropDownStyle = ComboBoxStyle.DropDownList;
            cbx_Subject.FormattingEnabled = true;
            cbx_Subject.Items.AddRange(new object[] { "None", "Math" });
            cbx_Subject.Location = new Point(533, 21);
            cbx_Subject.Margin = new Padding(5, 4, 5, 4);
            cbx_Subject.Name = "cbx_Subject";
            cbx_Subject.Size = new Size(188, 32);
            cbx_Subject.TabIndex = 8;
            // 
            // btn_Refresh
            // 
            btn_Refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btn_Refresh.Location = new Point(758, 21);
            btn_Refresh.Margin = new Padding(5, 4, 5, 4);
            btn_Refresh.Name = "btn_Refresh";
            btn_Refresh.Size = new Size(118, 32);
            btn_Refresh.TabIndex = 3;
            btn_Refresh.Text = "Refresh";
            btn_Refresh.UseVisualStyleBackColor = true;
            btn_Refresh.Click += btn_Refresh_Click;
            // 
            // pal_Bottom
            // 
            pal_Bottom.Controls.Add(btn_Delete);
            pal_Bottom.Controls.Add(btn_Update);
            pal_Bottom.Controls.Add(btn_ShowImage);
            pal_Bottom.Controls.Add(txt_ImagePath);
            pal_Bottom.Controls.Add(btn_OpenImage);
            pal_Bottom.Controls.Add(cbx_Correct);
            pal_Bottom.Controls.Add(txt_QuestionId);
            pal_Bottom.Controls.Add(dtp_Date);
            pal_Bottom.Controls.Add(btn_Add);
            pal_Bottom.Dock = DockStyle.Bottom;
            pal_Bottom.Location = new Point(0, 452);
            pal_Bottom.Margin = new Padding(5, 4, 5, 4);
            pal_Bottom.Name = "pal_Bottom";
            pal_Bottom.Size = new Size(969, 141);
            pal_Bottom.TabIndex = 4;
            // 
            // btn_Delete
            // 
            btn_Delete.Location = new Point(566, 72);
            btn_Delete.Name = "btn_Delete";
            btn_Delete.Size = new Size(112, 34);
            btn_Delete.TabIndex = 17;
            btn_Delete.Text = "Delete";
            btn_Delete.UseVisualStyleBackColor = true;
            btn_Delete.Click += btn_Delete_Click;
            // 
            // btn_Update
            // 
            btn_Update.Location = new Point(448, 72);
            btn_Update.Name = "btn_Update";
            btn_Update.Size = new Size(112, 34);
            btn_Update.TabIndex = 16;
            btn_Update.Text = "Update";
            btn_Update.UseVisualStyleBackColor = true;
            btn_Update.Click += btn_Update_Click;
            // 
            // btn_ShowImage
            // 
            btn_ShowImage.Location = new Point(769, 75);
            btn_ShowImage.Name = "btn_ShowImage";
            btn_ShowImage.Size = new Size(143, 34);
            btn_ShowImage.TabIndex = 15;
            btn_ShowImage.Text = "ShowImage";
            btn_ShowImage.UseVisualStyleBackColor = true;
            btn_ShowImage.Click += btn_ShowImage_Click;
            // 
            // txt_ImagePath
            // 
            txt_ImagePath.Location = new Point(503, 25);
            txt_ImagePath.Name = "txt_ImagePath";
            txt_ImagePath.ReadOnly = true;
            txt_ImagePath.Size = new Size(273, 30);
            txt_ImagePath.TabIndex = 14;
            // 
            // btn_OpenImage
            // 
            btn_OpenImage.Location = new Point(800, 23);
            btn_OpenImage.Name = "btn_OpenImage";
            btn_OpenImage.Size = new Size(112, 34);
            btn_OpenImage.TabIndex = 13;
            btn_OpenImage.Text = "Image";
            btn_OpenImage.UseVisualStyleBackColor = true;
            btn_OpenImage.Click += btn_OpenImage_Click;
            // 
            // cbx_Correct
            // 
            cbx_Correct.AutoSize = true;
            cbx_Correct.Location = new Point(223, 21);
            cbx_Correct.Margin = new Padding(5, 4, 5, 4);
            cbx_Correct.Name = "cbx_Correct";
            cbx_Correct.Size = new Size(72, 28);
            cbx_Correct.TabIndex = 12;
            cbx_Correct.Text = "正确";
            cbx_Correct.UseVisualStyleBackColor = true;
            // 
            // txt_QuestionId
            // 
            txt_QuestionId.Location = new Point(24, 75);
            txt_QuestionId.Margin = new Padding(5, 4, 5, 4);
            txt_QuestionId.Name = "txt_QuestionId";
            txt_QuestionId.Size = new Size(288, 30);
            txt_QuestionId.TabIndex = 11;
            // 
            // dtp_Date
            // 
            dtp_Date.Location = new Point(24, 21);
            dtp_Date.MaxDate = new DateTime(2100, 12, 31, 0, 0, 0, 0);
            dtp_Date.MinDate = new DateTime(1900, 1, 1, 0, 0, 0, 0);
            dtp_Date.Name = "dtp_Date";
            dtp_Date.Size = new Size(189, 30);
            dtp_Date.TabIndex = 4;
            dtp_Date.Value = new DateTime(1983, 1, 1, 0, 1, 0, 0);
            // 
            // btn_Add
            // 
            btn_Add.Location = new Point(322, 74);
            btn_Add.Margin = new Padding(5, 4, 5, 4);
            btn_Add.Name = "btn_Add";
            btn_Add.Size = new Size(118, 32);
            btn_Add.TabIndex = 6;
            btn_Add.Text = "Add";
            btn_Add.UseVisualStyleBackColor = true;
            btn_Add.Click += btn_Add_Click;
            // 
            // UclPerformance
            // 
            AutoScaleDimensions = new SizeF(11F, 24F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(splitContainer1);
            Margin = new Padding(5, 4, 5, 4);
            Name = "UclPerformance";
            Size = new Size(1179, 593);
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
        private TextBox txt_QuestionId;
        private CheckBox cbx_Correct;
        private TextBox txt_ImagePath;
        private Button btn_OpenImage;
        private Button btn_ShowImage;
        private Button btn_Delete;
        private Button btn_Update;
    }
}
