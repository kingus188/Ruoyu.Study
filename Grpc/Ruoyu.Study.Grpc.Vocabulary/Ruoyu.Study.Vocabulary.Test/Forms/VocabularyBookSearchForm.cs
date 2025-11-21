using System.Windows.Forms;

namespace Ruoyu.Study.Vocabulary.Test.Forms
{
    public partial class VocabularyBookSearchForm : Form
    {
        public string Keyword { get; private set; }
        public int Page { get; private set; }
        public int PageSize { get; private set; }
        public bool IsConfirmed { get; private set; }
        
        public VocabularyBookSearchForm()
        {
            InitializeComponent();
            // 设置默认分页参数
            nudPage.Value = 1;
            nudSize.Value = 10;
            
            // 配置响应式布局
            ConfigureResponsiveLayout();
        }
        
        // 配置响应式布局
        private void ConfigureResponsiveLayout()
        {
            // 确保表单有最小大小限制
            this.MinimumSize = new Size(400, 250);
            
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
                    break;
                }
            }
        }
        
        private void btnSearch_Click(object sender, System.EventArgs e)
        {
            Keyword = txtKeyword.Text.Trim();
            Page = (int)nudPage.Value;
            PageSize = (int)nudSize.Value;
            
            // 验证页码和每页大小
            if (Page < 1)
            {
                MessageBox.Show("页码必须大于等于1", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            
            if (PageSize < 1 || PageSize > 100)
            {
                MessageBox.Show("每页大小必须在1-100之间", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            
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
