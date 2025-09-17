namespace Ruoyu.Study.Client.Controls;

partial class UclKnowledge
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

    #region 组件设计器生成的代码

    /// <summary> 
    /// 设计器支持所需的方法 - 不要修改
    /// 使用代码编辑器修改此方法的内容。
    /// </summary>
    private void InitializeComponent()
    {
        panelTop = new System.Windows.Forms.Panel();
        cmbPageSize = new System.Windows.Forms.ComboBox();
        lblPageSize = new System.Windows.Forms.Label();
        lblPageInfo = new System.Windows.Forms.Label();
        btnLastPage = new System.Windows.Forms.Button();
        btnNextPage = new System.Windows.Forms.Button();
        btnPrevPage = new System.Windows.Forms.Button();
        btnFirstPage = new System.Windows.Forms.Button();
        cmbSubject = new System.Windows.Forms.ComboBox();
        label3 = new System.Windows.Forms.Label();
        cmbGrade = new System.Windows.Forms.ComboBox();
        label2 = new System.Windows.Forms.Label();
        btnRefresh = new System.Windows.Forms.Button();
        txtSearchName = new System.Windows.Forms.TextBox();
        label1 = new System.Windows.Forms.Label();
        btnSearch = new System.Windows.Forms.Button();
        btnEdit = new System.Windows.Forms.Button();
        btnAdd = new System.Windows.Forms.Button();
        knowledgeDataGridView = new System.Windows.Forms.DataGridView();
        Id = new System.Windows.Forms.DataGridViewTextBoxColumn();
        ParentId = new System.Windows.Forms.DataGridViewTextBoxColumn();
        KnowledgeName = new System.Windows.Forms.DataGridViewTextBoxColumn();
        Description = new System.Windows.Forms.DataGridViewTextBoxColumn();
        SubjectId = new System.Windows.Forms.DataGridViewTextBoxColumn();
        GradeId = new System.Windows.Forms.DataGridViewTextBoxColumn();
        panelTop.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)knowledgeDataGridView).BeginInit();
        SuspendLayout();
        // 
        // panelTop
        // 
        panelTop.Controls.Add(cmbPageSize);
        panelTop.Controls.Add(lblPageSize);
        panelTop.Controls.Add(lblPageInfo);
        panelTop.Controls.Add(btnLastPage);
        panelTop.Controls.Add(btnNextPage);
        panelTop.Controls.Add(btnPrevPage);
        panelTop.Controls.Add(btnFirstPage);
        panelTop.Controls.Add(cmbSubject);
        panelTop.Controls.Add(label3);
        panelTop.Controls.Add(cmbGrade);
        panelTop.Controls.Add(label2);
        panelTop.Controls.Add(btnRefresh);
        panelTop.Controls.Add(txtSearchName);
        panelTop.Controls.Add(label1);
        panelTop.Controls.Add(btnSearch);
        panelTop.Controls.Add(btnEdit);
        panelTop.Controls.Add(btnAdd);
        panelTop.Dock = System.Windows.Forms.DockStyle.Top;
        panelTop.Location = new System.Drawing.Point(0, 0);
        panelTop.Name = "panelTop";
        panelTop.Size = new System.Drawing.Size(800, 120);
        panelTop.TabIndex = 0;
        // 
        // cmbPageSize
        // 
        cmbPageSize.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        cmbPageSize.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        cmbPageSize.FormattingEnabled = true;
        cmbPageSize.Items.AddRange(new object[] { "10", "20", "50", "100" });
        cmbPageSize.Location = new System.Drawing.Point(390, 86);
        cmbPageSize.Name = "cmbPageSize";
        cmbPageSize.Size = new System.Drawing.Size(60, 25);
        cmbPageSize.TabIndex = 17;
        cmbPageSize.SelectedIndexChanged += cmbPageSize_SelectedIndexChanged;
        // 
        // lblPageSize
        // 
        lblPageSize.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        lblPageSize.AutoSize = true;
        lblPageSize.Location = new System.Drawing.Point(320, 90);
        lblPageSize.Name = "lblPageSize";
        lblPageSize.Size = new System.Drawing.Size(59, 17);
        lblPageSize.TabIndex = 16;
        lblPageSize.Text = "每页数量:";
        // 
        // lblPageInfo
        // 
        lblPageInfo.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        lblPageInfo.AutoEllipsis = true;
        lblPageInfo.Location = new System.Drawing.Point(610, 85);
        lblPageInfo.Name = "lblPageInfo";
        lblPageInfo.Size = new System.Drawing.Size(170, 17);
        lblPageInfo.TabIndex = 15;
        lblPageInfo.Text = "分页信息";
        lblPageInfo.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        // 
        // btnLastPage
        // 
        btnLastPage.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        btnLastPage.Location = new System.Drawing.Point(565, 80);
        btnLastPage.Name = "btnLastPage";
        btnLastPage.Size = new System.Drawing.Size(40, 30);
        btnLastPage.TabIndex = 14;
        btnLastPage.Text = ">>";
        btnLastPage.UseVisualStyleBackColor = true;
        btnLastPage.Click += btnLastPage_Click;
        // 
        // btnNextPage
        // 
        btnNextPage.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        btnNextPage.Location = new System.Drawing.Point(520, 80);
        btnNextPage.Name = "btnNextPage";
        btnNextPage.Size = new System.Drawing.Size(40, 30);
        btnNextPage.TabIndex = 13;
        btnNextPage.Text = ">";
        btnNextPage.UseVisualStyleBackColor = true;
        btnNextPage.Click += btnNextPage_Click;
        // 
        // btnPrevPage
        // 
        btnPrevPage.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        btnPrevPage.Location = new System.Drawing.Point(270, 80);
        btnPrevPage.Name = "btnPrevPage";
        btnPrevPage.Size = new System.Drawing.Size(40, 30);
        btnPrevPage.TabIndex = 12;
        btnPrevPage.Text = "<";
        btnPrevPage.UseVisualStyleBackColor = true;
        btnPrevPage.Click += btnPrevPage_Click;
        // 
        // btnFirstPage
        // 
        btnFirstPage.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        btnFirstPage.Location = new System.Drawing.Point(225, 80);
        btnFirstPage.Name = "btnFirstPage";
        btnFirstPage.Size = new System.Drawing.Size(40, 30);
        btnFirstPage.TabIndex = 11;
        btnFirstPage.Text = "<<";
        btnFirstPage.UseVisualStyleBackColor = true;
        btnFirstPage.Click += btnFirstPage_Click;
        // 
        // cmbSubject
        // 
        cmbSubject.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        cmbSubject.FormattingEnabled = true;
        cmbSubject.Location = new System.Drawing.Point(450, 45);
        cmbSubject.Name = "cmbSubject";
        cmbSubject.Size = new System.Drawing.Size(121, 25);
        cmbSubject.TabIndex = 10;
        // 
        // label3
        // 
        label3.AutoSize = true;
        label3.Location = new System.Drawing.Point(410, 48);
        label3.Name = "label3";
        label3.Size = new System.Drawing.Size(35, 17);
        label3.TabIndex = 9;
        label3.Text = "学科:";
        // 
        // cmbGrade
        // 
        cmbGrade.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        cmbGrade.FormattingEnabled = true;
        cmbGrade.Location = new System.Drawing.Point(280, 45);
        cmbGrade.Name = "cmbGrade";
        cmbGrade.Size = new System.Drawing.Size(121, 25);
        cmbGrade.TabIndex = 8;
        // 
        // label2
        // 
        label2.AutoSize = true;
        label2.Location = new System.Drawing.Point(240, 48);
        label2.Name = "label2";
        label2.Size = new System.Drawing.Size(35, 17);
        label2.TabIndex = 7;
        label2.Text = "年级:";
        // 
        // btnRefresh
        // 
        btnRefresh.Location = new System.Drawing.Point(680, 45);
        btnRefresh.Name = "btnRefresh";
        btnRefresh.Size = new System.Drawing.Size(75, 30);
        btnRefresh.TabIndex = 6;
        btnRefresh.Text = "刷新";
        btnRefresh.UseVisualStyleBackColor = true;
        btnRefresh.Click += btnRefresh_Click;
        // 
        // txtSearchName
        // 
        txtSearchName.Location = new System.Drawing.Point(60, 45);
        txtSearchName.Name = "txtSearchName";
        txtSearchName.Size = new System.Drawing.Size(150, 23);
        txtSearchName.TabIndex = 5;
        // 
        // label1
        // 
        label1.AutoSize = true;
        label1.Location = new System.Drawing.Point(20, 48);
        label1.Name = "label1";
        label1.Size = new System.Drawing.Size(35, 17);
        label1.TabIndex = 4;
        label1.Text = "名称:";
        // 
        // btnSearch
        // 
        btnSearch.Location = new System.Drawing.Point(590, 45);
        btnSearch.Name = "btnSearch";
        btnSearch.Size = new System.Drawing.Size(75, 30);
        btnSearch.TabIndex = 3;
        btnSearch.Text = "搜索";
        btnSearch.UseVisualStyleBackColor = true;
        btnSearch.Click += btnSearch_Click;
        // 
        // btnEdit
        // 
        btnEdit.Enabled = false;
        btnEdit.Location = new System.Drawing.Point(90, 10);
        btnEdit.Name = "btnEdit";
        btnEdit.Size = new System.Drawing.Size(75, 30);
        btnEdit.TabIndex = 1;
        btnEdit.Text = "编辑";
        btnEdit.UseVisualStyleBackColor = true;
        btnEdit.Click += btnEdit_Click;
        // 
        // btnAdd
        // 
        btnAdd.Location = new System.Drawing.Point(10, 10);
        btnAdd.Name = "btnAdd";
        btnAdd.Size = new System.Drawing.Size(75, 30);
        btnAdd.TabIndex = 0;
        btnAdd.Text = "新增";
        btnAdd.UseVisualStyleBackColor = true;
        btnAdd.Click += btnAdd_Click;
        // 
        // knowledgeDataGridView
        // 
        knowledgeDataGridView.AllowUserToAddRows = false;
        knowledgeDataGridView.AllowUserToDeleteRows = false;
        knowledgeDataGridView.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        knowledgeDataGridView.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { Id, ParentId, KnowledgeName, Description, SubjectId, GradeId });
        knowledgeDataGridView.Dock = System.Windows.Forms.DockStyle.Fill;
        knowledgeDataGridView.Location = new System.Drawing.Point(0, 120);
        knowledgeDataGridView.Name = "knowledgeDataGridView";
        knowledgeDataGridView.ReadOnly = true;
        knowledgeDataGridView.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
        knowledgeDataGridView.Size = new System.Drawing.Size(800, 330);
        knowledgeDataGridView.TabIndex = 1;
        knowledgeDataGridView.SelectionChanged += knowledgeDataGridView_SelectionChanged;
        // 
        // Id
        // 
        Id.DataPropertyName = "Id";
        Id.HeaderText = "ID";
        Id.Name = "Id";
        Id.ReadOnly = true;
        // 
        // ParentId
        // 
        ParentId.DataPropertyName = "ParentId";
        ParentId.HeaderText = "父级ID";
        ParentId.Name = "ParentId";
        ParentId.ReadOnly = true;
        // 
        // KnowledgeName
        // 
        KnowledgeName.DataPropertyName = "Name";
        KnowledgeName.HeaderText = "名称";
        KnowledgeName.Name = "KnowledgeName";
        KnowledgeName.ReadOnly = true;
        // 
        // Description
        // 
        Description.DataPropertyName = "Description";
        Description.HeaderText = "描述";
        Description.Name = "Description";
        Description.ReadOnly = true;
        // 
        // SubjectId
        // 
        SubjectId.DataPropertyName = "Subject";
        SubjectId.HeaderText = "学科";
        SubjectId.Name = "SubjectId";
        SubjectId.ReadOnly = true;
        // 
        // GradeId
        // 
        GradeId.DataPropertyName = "Grade";
        GradeId.HeaderText = "年级";
        GradeId.Name = "GradeId";
        GradeId.ReadOnly = true;
        // 
        // UclKnowledge
        // 
        AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        Controls.Add(knowledgeDataGridView);
        Controls.Add(panelTop);
        Name = "UclKnowledge";
        Size = new System.Drawing.Size(800, 450);
        panelTop.ResumeLayout(false);
        panelTop.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)knowledgeDataGridView).EndInit();
        ResumeLayout(false);

    }

    #endregion

    private System.Windows.Forms.Panel panelTop;
    private System.Windows.Forms.DataGridView knowledgeDataGridView;
    private System.Windows.Forms.Button btnAdd;
    private System.Windows.Forms.Button btnEdit;
    private System.Windows.Forms.TextBox txtSearchName;
    private System.Windows.Forms.Label label1;
    private System.Windows.Forms.Button btnSearch;
    private System.Windows.Forms.Button btnRefresh;
    private System.Windows.Forms.ComboBox cmbGrade;
    private System.Windows.Forms.Label label2;
    private System.Windows.Forms.ComboBox cmbSubject;
    private System.Windows.Forms.Label label3;
    private System.Windows.Forms.Button btnLastPage;
    private System.Windows.Forms.Button btnNextPage;
    private System.Windows.Forms.Button btnPrevPage;
    private System.Windows.Forms.Button btnFirstPage;
    private System.Windows.Forms.Label lblPageInfo;
    private System.Windows.Forms.Label lblPageSize;
    private System.Windows.Forms.ComboBox cmbPageSize;
    private System.Windows.Forms.DataGridViewTextBoxColumn Id;
    private System.Windows.Forms.DataGridViewTextBoxColumn ParentId;
    private System.Windows.Forms.DataGridViewTextBoxColumn KnowledgeName;
    private System.Windows.Forms.DataGridViewTextBoxColumn Description;
    private System.Windows.Forms.DataGridViewTextBoxColumn SubjectId;
    private System.Windows.Forms.DataGridViewTextBoxColumn GradeId;
}