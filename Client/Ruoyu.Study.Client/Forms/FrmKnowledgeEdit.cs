using Ruoyu.App.Study.Dto;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    public partial class FrmKnowledgeEdit : Form
    {
        // 用于存储窗体间传递的数据
        public AddKnowledgeDto KnowledgeData { get; private set; }

        // 构造函数，根据传入的 dto 决定是编辑还是添加
        public FrmKnowledgeEdit(KnowledgeDto dtoToEdit)
        {
            InitializeComponent();

            if (dtoToEdit != null)
            {
                // 编辑模式
                this.Text = "编辑知识点";
                // 将传入的 dto 数据填充到控件中
                txtParentId.Text = dtoToEdit.ParentId;
                txtName.Text = dtoToEdit.Name ?? "";
                txtDescription.Text = dtoToEdit.Description ?? "";
                // 注意：Grade 和 Subject 是 int?，需要处理 null 值
                txtGrade.Text = dtoToEdit.Grade?.ToString() ?? "";
                txtSubject.Text = dtoToEdit.Subject?.ToString() ?? "";

                // 创建一个副本用于编辑，避免直接修改原始数据
                KnowledgeData = new AddKnowledgeDto
                {
                    ParentId = dtoToEdit.ParentId,
                    Name = dtoToEdit.Name,
                    Description = dtoToEdit.Description,
                    Grade = dtoToEdit.Grade,
                    Subject = dtoToEdit.Subject
                };
            }
            else
            {
                // 添加模式
                this.Text = "添加知识点";
                // 初始化为空或默认值
                KnowledgeData = new AddKnowledgeDto();
            }
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            // 验证输入
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("知识点名称不能为空。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtName.Focus();
                return;
            }

            // 尝试解析 Grade 和 Subject (如果输入了的话)
            int? grade = null;
            int? subject = null;
            if (!string.IsNullOrWhiteSpace(txtGrade.Text))
            {
                if (int.TryParse(txtGrade.Text.Trim(), out int g))
                {
                    grade = g;
                }
                else
                {
                    MessageBox.Show("年级必须是有效的整数。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtGrade.Focus();
                    return;
                }
            }
            if (!string.IsNullOrWhiteSpace(txtSubject.Text))
            {
                if (int.TryParse(txtSubject.Text.Trim(), out int s))
                {
                    subject = s;
                }
                else
                {
                    MessageBox.Show("科目必须是有效的整数。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtSubject.Focus();
                    return;
                }
            }

            // 更新 KnowledgeData 对象
            KnowledgeData.ParentId = txtParentId.Text.Trim();
            KnowledgeData.Name = txtName.Text.Trim();
            KnowledgeData.Description = txtDescription.Text.Trim();
            KnowledgeData.Grade = grade;
            KnowledgeData.Subject = subject;

            // 设置 DialogResult 为 OK，表示操作成功
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            // 设置 DialogResult 为 Cancel，表示取消操作
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }
    }
}