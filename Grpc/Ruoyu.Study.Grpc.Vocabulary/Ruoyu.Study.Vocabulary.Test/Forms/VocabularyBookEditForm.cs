using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Forms
{
    public partial class VocabularyBookEditForm : Form
    {
        public bool IsConfirmed { get; private set; } = false;
        public VocabularyBookDto Book { get; private set; }
        
        public VocabularyBookEditForm(string title, VocabularyBookDto? book = null)
        {
            InitializeComponent();
            this.Text = title;
            
            // 配置响应式布局
            ConfigureResponsiveLayout();
            
            // 如果是编辑模式，加载已有数据
            if (book != null)
            {
                txtId.Text = book.Id;
                txtId.ReadOnly = true; // 编辑模式下ID只读
                txtId.BackColor = System.Drawing.SystemColors.Control;
                txtBookName.Text = book.BookName;
                txtDescription.Text = book.Description;
            }
            else
            {
                // 添加模式，生成新ID
                txtId.Text = System.Guid.NewGuid().ToString();
                txtId.ReadOnly = true; // 添加模式下ID也只读，因为是自动生成的
                txtId.BackColor = System.Drawing.SystemColors.Control;
            }
        }
        
        // 配置响应式布局
        private void ConfigureResponsiveLayout()
        {
            // 确保表单有最小大小限制
            this.MinimumSize = new Size(400, 300);
            
            // 如果表单包含TableLayoutPanel，配置其响应式行为
            foreach (Control control in this.Controls)
            {
                if (control is TableLayoutPanel tableLayoutPanel)
                {
                    tableLayoutPanel.Dock = DockStyle.Fill;
                    // 确保列样式是百分比的，以便响应式调整
                    foreach (ColumnStyle style in tableLayoutPanel.ColumnStyles)
                    {
                        if (style.SizeType == SizeType.Absolute && style.Width > 150)
                        {
                            style.SizeType = SizeType.Percent;
                            style.Width = 70;
                        }
                    }
                    // 确保描述行可以自动调整高度
                    foreach (RowStyle style in tableLayoutPanel.RowStyles)
                    {
                        if (style.SizeType == SizeType.Absolute && style.Height > 50)
                        {
                            style.SizeType = SizeType.Percent;
                            style.Height = 40;
                        }
                    }
                    break;
                }
            }
        }
        
        private void btnConfirm_Click(object sender, System.EventArgs e)
        {
            // 验证输入
            if (string.IsNullOrWhiteSpace(txtBookName.Text))
            {
                MessageBox.Show("请输入单词本名称", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            
            // 创建单词本对象
            Book = new VocabularyBookDto
            {
                Id = txtId.Text,
                BookName = txtBookName.Text.Trim(),
                Description = txtDescription.Text.Trim()
            };
            
            IsConfirmed = true;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
        
        private void btnCancel_Click(object sender, System.EventArgs e)
        {
            IsConfirmed = false;
            this.Close();
        }
    }
}
