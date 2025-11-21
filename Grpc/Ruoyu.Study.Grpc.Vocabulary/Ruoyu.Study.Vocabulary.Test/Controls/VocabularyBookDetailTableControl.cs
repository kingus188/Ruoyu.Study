using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookDetailTableControl : UserControl
    {
        public VocabularyBookDetailTableControl()
        {
            InitializeComponent();
            ConfigureResponsiveLayout();
            ClearData();
        }
        
        // 配置响应式布局
        private void ConfigureResponsiveLayout()
        {
            this.Dock = DockStyle.Fill;
            
            // 创建TableLayoutPanel作为主容器
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.Padding = new Padding(10);
            tableLayoutPanel.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            
            // 配置列样式 - 两列布局
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100F)); // 标签列
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));  // 输入控件列
            
            // 配置行样式
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F)); // ID行
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F)); // 名称行
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F)); // 描述行
            
            // 查找并配置现有控件
            foreach (Control control in this.Controls)
            {
                // 移除现有控件
                this.Controls.Remove(control);
                
                // 根据控件名称添加到适当位置
                switch (control.Name)
                {
                    case "lblId":
                        tableLayoutPanel.Controls.Add(control, 0, 0);
                        control.Dock = DockStyle.Fill;
                        if (control is Label idLabel) {
                            idLabel.TextAlign = ContentAlignment.MiddleRight;
                        }
                        break;
                    case "txtId":
                        tableLayoutPanel.Controls.Add(control, 1, 0);
                        control.Dock = DockStyle.Fill;
                        break;
                    case "lblName":
                        tableLayoutPanel.Controls.Add(control, 0, 1);
                        control.Dock = DockStyle.Fill;
                        if (control is Label nameLabel) {
                            nameLabel.TextAlign = ContentAlignment.MiddleRight;
                        }
                        break;
                    case "txtName":
                        tableLayoutPanel.Controls.Add(control, 1, 1);
                        control.Dock = DockStyle.Fill;
                        break;
                    case "lblDescription":
                        tableLayoutPanel.Controls.Add(control, 0, 2);
                        control.Dock = DockStyle.Fill;
                        if (control is Label descLabel) {
                            descLabel.TextAlign = ContentAlignment.MiddleRight;
                        }
                        break;
                    case "txtDescription":
                        // 描述文本框可以占据更多空间
                        tableLayoutPanel.RowStyles[2].Height = 80F;
                        tableLayoutPanel.Controls.Add(control, 1, 2);
                        control.Dock = DockStyle.Fill;
                        if (control is TextBox textBox) 
                        {
                            textBox.Multiline = true;
                            textBox.ScrollBars = ScrollBars.Vertical;
                        }
                        break;
                }
            }
            
            // 添加大小改变事件处理
            this.SizeChanged += OnSizeChanged;
            
            // 将TableLayoutPanel添加到控件
            this.Controls.Add(tableLayoutPanel);
        }
        
        private void OnSizeChanged(object? sender, EventArgs e)
        {
            // 确保在大小改变时文本框等控件能够正确调整
            this.Refresh();
        }

        public void SetBookData(VocabularyBookDto book)
        {
            if (book != null)
            {
                txtId.Text = book.Id;
                txtBookName.Text = book.BookName;
                txtDescription.Text = book.Description;
                // 移除对不存在的属性的引用
                txtCreatedTime.Text = string.Empty;
                txtUpdatedTime.Text = string.Empty;
            }
            else
            {
                ClearData();
            }
        }

        public void ClearData()
        {
            txtId.Text = string.Empty;
            txtBookName.Text = string.Empty;
            txtDescription.Text = string.Empty;
            txtCreatedTime.Text = string.Empty;
            txtUpdatedTime.Text = string.Empty;
        }

        // 提供获取界面输入数据的方法
        public VocabularyBookDto GetBookData()
        {
            return new VocabularyBookDto
            {
                Id = txtId.Text.Trim(),
                BookName = txtBookName.Text.Trim(),
                Description = txtDescription.Text.Trim()
            };
        }

        // 启用或禁用编辑功能
        public void SetReadOnly(bool readOnly)
        {
            txtBookName.ReadOnly = readOnly;
            txtDescription.ReadOnly = readOnly;
        }
    }
}