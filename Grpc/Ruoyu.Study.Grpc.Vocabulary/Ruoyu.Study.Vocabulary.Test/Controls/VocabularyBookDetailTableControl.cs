using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookDetailTableControl : UserControl
    {
        public VocabularyBookDetailTableControl()
        {
            InitializeComponent();
            ClearData();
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