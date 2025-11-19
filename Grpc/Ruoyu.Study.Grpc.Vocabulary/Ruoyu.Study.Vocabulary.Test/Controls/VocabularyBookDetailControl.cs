using System.Windows.Forms;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookDetailControl : UserControl
    {
        public VocabularyBookDetailControl()
        {
            InitializeComponent();
        }

        public void SetBookData(object bookData)
        {
            // 清除之前的数据
            ClearData();
            
            if (bookData != null)
            {
                // 反射设置控件值
                var properties = bookData.GetType().GetProperties();
                foreach (var prop in properties)
                {
                    var value = prop.GetValue(bookData)?.ToString() ?? string.Empty;
                    
                    // 根据属性名设置对应的标签
                    switch (prop.Name)
                    {
                        case "Id":
                            txtId.Text = value;
                            break;
                        case "Name":
                            txtName.Text = value;
                            break;
                        case "Description":
                            txtDescription.Text = value;
                            break;
                        case "CreatedTime":
                            txtCreatedTime.Text = value;
                            break;
                        case "UpdatedTime":
                            txtUpdatedTime.Text = value;
                            break;
                    }
                }
            }
        }

        public void ClearData()
        {
            txtId.Clear();
            txtName.Clear();
            txtDescription.Clear();
            txtCreatedTime.Clear();
            txtUpdatedTime.Clear();
        }
    }
}