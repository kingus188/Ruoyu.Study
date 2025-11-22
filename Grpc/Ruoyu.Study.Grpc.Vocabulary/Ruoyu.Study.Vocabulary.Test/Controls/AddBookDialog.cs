using System;
using System.Windows.Forms;
using Google.Protobuf.WellKnownTypes;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class AddBookDialog : Form
    {
        private TextBox txtBookName;
        private TextBox txtDescription;
        private ComboBox cmbCategory;
        private ComboBox cmbEducationLevel;
        private ComboBox cmbGrade;
        private ComboBox cmbStatus;
        private Button btnSave;
        private Button btnCancel;
        private TableLayoutPanel mainLayout;
        private GroupBox bookInfoGroup;
        private TableLayoutPanel bookInfoLayout;
        private Label lblBookName;
        private Label lblDescription;
        private Label lblCategory;
        private Label lblEducationLevel;
        private Label lblGrade;
        private Label lblStatus;

        public VocabularyBookDto Book { get; private set; }
        public bool IsConfirmed { get; private set; }

        public AddBookDialog()
        {
            InitializeComponent();
            LoadComboBoxData();
        }

        private void InitializeComponent()
        {
            this.Text = "新增单词本";
            this.Size = new System.Drawing.Size(500, 400);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            // 初始化控件
            mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 20, 20, 20),
                RowCount = 2,
                ColumnCount = 1
            };

            // 设置行高：内容区域自适应，按钮区域固定高度
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));

            // 书籍信息分组
            bookInfoGroup = new GroupBox
            {
                Text = "单词本信息",
                Dock = DockStyle.Fill,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Bold)
            };

            // 书籍信息布局
            bookInfoLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(15, 15, 15, 15),
                RowCount = 6,
                ColumnCount = 2,
                BackColor = System.Drawing.Color.White
            };

            // 设置列宽：标签列30%，输入列70%
            bookInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            bookInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));

            // 设置行高：每行等高
            for (int i = 0; i < 6; i++)
            {
                bookInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 16.67F));
            }

            // 初始化标签和输入控件
            lblBookName = new Label
            {
                Text = "单词本名称：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            txtBookName = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5)
            };

            lblDescription = new Label
            {
                Text = "描述：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            txtDescription = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Multiline = true,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5),
                Height = 60,
                ScrollBars = ScrollBars.Vertical
            };

            lblCategory = new Label
            {
                Text = "分类：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            cmbCategory = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            lblEducationLevel = new Label
            {
                Text = "教育阶段：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            cmbEducationLevel = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            lblGrade = new Label
            {
                Text = "年级：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            cmbGrade = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            lblStatus = new Label
            {
                Text = "状态：",
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                Margin = new Padding(0, 10, 10, 0)
            };

            cmbStatus = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F),
                Margin = new Padding(0, 5, 0, 5),
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            // 按钮区域
            var buttonPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 10, 0, 0)
            };

            btnSave = new Button
            {
                Text = "保存",
                Size = new System.Drawing.Size(100, 35),
                Location = new System.Drawing.Point(280, 10),
                BackColor = System.Drawing.Color.FromArgb(0, 123, 255),
                ForeColor = System.Drawing.Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Bold)
            };

            btnCancel = new Button
            {
                Text = "取消",
                Size = new System.Drawing.Size(100, 35),
                Location = new System.Drawing.Point(390, 10),
                BackColor = System.Drawing.Color.FromArgb(108, 117, 125),
                ForeColor = System.Drawing.Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Bold)
            };

            // 添加控件到布局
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

            bookInfoGroup.Controls.Add(bookInfoLayout);
            buttonPanel.Controls.Add(btnSave);
            buttonPanel.Controls.Add(btnCancel);

            mainLayout.Controls.Add(bookInfoGroup, 0, 0);
            mainLayout.Controls.Add(buttonPanel, 0, 1);

            this.Controls.Add(mainLayout);

            // 绑定事件
            btnSave.Click += BtnSave_Click;
            btnCancel.Click += BtnCancel_Click;
            cmbEducationLevel.SelectedIndexChanged += CmbEducationLevel_SelectedIndexChanged;
        }

        private void LoadComboBoxData()
        {
            // 加载状态下拉框数据
            cmbStatus.Items.AddRange(new[] { "启用", "禁用" });
            cmbStatus.SelectedIndex = 0;

            // 加载分类下拉框数据
            cmbCategory.Items.AddRange(new[] { "基础词汇", "进阶词汇", "专业词汇", "考试词汇", "其他" });
            cmbCategory.SelectedIndex = 0;

            // 加载教育阶段下拉框数据
            cmbEducationLevel.Items.AddRange(new[] { "小学", "初中", "高中", "大学", "成人教育", "其他" });
            cmbEducationLevel.SelectedIndex = 0;

            // 初始化年级下拉框
            UpdateGradeComboBox();
        }

        private void UpdateGradeComboBox()
        {
            cmbGrade.Items.Clear();
            string educationLevel = cmbEducationLevel.SelectedItem?.ToString() ?? "";

            switch (educationLevel)
            {
                case "小学":
                    cmbGrade.Items.AddRange(new[] { "一年级", "二年级", "三年级", "四年级", "五年级", "六年级" });
                    break;
                case "初中":
                    cmbGrade.Items.AddRange(new[] { "初一", "初二", "初三" });
                    break;
                case "高中":
                    cmbGrade.Items.AddRange(new[] { "高一", "高二", "高三" });
                    break;
                case "大学":
                    cmbGrade.Items.AddRange(new[] { "大一", "大二", "大三", "大四", "研究生", "博士生" });
                    break;
                case "成人教育":
                case "其他":
                    cmbGrade.Items.AddRange(new[] { "初级", "中级", "高级" });
                    break;
                default:
                    cmbGrade.Items.AddRange(new[] { "一年级", "二年级", "三年级", "四年级", "五年级", "六年级" });
                    break;
            }

            if (cmbGrade.Items.Count > 0)
                cmbGrade.SelectedIndex = 0;
        }

        private void CmbEducationLevel_SelectedIndexChanged(object? sender, EventArgs e)
        {
            UpdateGradeComboBox();
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (ValidateInput())
            {
                Book = new VocabularyBookDto
                {
                    Id = Guid.NewGuid().ToString(),
                    BookName = txtBookName.Text.Trim(),
                    Description = txtDescription.Text.Trim(),
                    Category = cmbCategory.SelectedItem?.ToString() ?? "基础词汇",
                    EducationLevel = cmbEducationLevel.SelectedItem?.ToString() ?? "小学",
                    Grade = cmbGrade.SelectedItem?.ToString() ?? "一年级",
                    Publisher = "",
                    DisplayOrder = 0,
                    IconUrl = "",
                    Status = cmbStatus.SelectedItem?.ToString() == "启用"
                };

                IsConfirmed = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private void BtnCancel_Click(object? sender, EventArgs e)
        {
            IsConfirmed = false;
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private bool ValidateInput()
        {
            if (string.IsNullOrWhiteSpace(txtBookName.Text))
            {
                MessageBox.Show("请输入单词本名称！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBookName.Focus();
                return false;
            }

            if (txtBookName.Text.Length > 100)
            {
                MessageBox.Show("单词本名称不能超过100个字符！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBookName.Focus();
                return false;
            }

            if (txtDescription.Text.Length > 500)
            {
                MessageBox.Show("描述不能超过500个字符！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtDescription.Focus();
                return false;
            }

            return true;
        }
    }
}