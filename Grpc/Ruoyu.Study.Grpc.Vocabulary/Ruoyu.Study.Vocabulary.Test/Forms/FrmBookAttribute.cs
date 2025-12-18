using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Forms
{
    public partial class FrmBookAttribute : Form
    {
        private readonly VocabularyBookGrpcService.VocabularyBookGrpcServiceClient _client;
        
        public VocabularyBookDto Book { get; private set; }
        public bool IsConfirmed { get; private set; }

        public FrmBookAttribute() : this(null)
        {
        }

        public FrmBookAttribute(IGrpcClientFactory grpcClientFactory)
        {
            // 如果提供了gRPC客户端工厂，则创建客户端
            if (grpcClientFactory != null)
            {
                _client = grpcClientFactory.Get<VocabularyBookGrpcService.VocabularyBookGrpcServiceClient>("vocabulary");
            }
            
            InitializeComponent();
            LoadComboBoxData();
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

        private async void BtnSave_Click(object? sender, EventArgs e)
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

                // 默认认为操作是成功的
                bool operationSuccess = true;
                string errorMessage = "";

                // 如果有gRPC客户端，则调用远程服务添加单词本
                if (_client != null)
                {
                    try
                    {
                        var response = await _client.AddAsync(Book);
                        if (!response.Success)
                        {
                            operationSuccess = false;
                            errorMessage = response.ErrorMessage;
                        }
                    }
                    catch (Exception ex)
                    {
                        operationSuccess = false;
                        errorMessage = ex.Message;
                    }
                }
                else
                {
                    // 如果客户端未初始化，显示错误信息
                    operationSuccess = false;
                    errorMessage = "gRPC客户端未初始化，无法添加单词本";
                }

                // 根据操作结果进行处理
                if (operationSuccess)
                {
                    // 显示具体的添加结果
                    string resultMessage = $"单词本添加成功！\n\n" +
                                         $"ID: {Book.Id}\n" +
                                         $"名称: {Book.BookName}\n" +
                                         $"分类: {Book.Category}\n" +
                                         $"教育阶段: {Book.EducationLevel}\n" +
                                         $"年级: {Book.Grade}\n" +
                                         $"状态: {(Book.Status ? "启用" : "禁用")}\n" +
                                         $"描述: {Book.Description}";
                    
                    MessageBox.Show(resultMessage, "添加成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    
                    IsConfirmed = true;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    MessageBox.Show($"添加单词本失败：{errorMessage}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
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