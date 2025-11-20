using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookListControl : UserControl
    {
        public VocabularyBookListControl()
        {
            InitializeComponent();
            InitializeDataGridView();
        }

        private void InitializeDataGridView()
        {
            // 设置DataGridView属性
            dgvBooks.AutoGenerateColumns = false;
            dgvBooks.AllowUserToAddRows = false;
            dgvBooks.ReadOnly = true;
            dgvBooks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvBooks.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            
            // 添加列
            dgvBooks.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Id",
                HeaderText = "ID",
                FillWeight = 20
            });
            
            dgvBooks.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "BookName",
                HeaderText = "名称",
                FillWeight = 30
            });
            
            dgvBooks.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Description",
                HeaderText = "描述",
                FillWeight = 50
            });
        }

        public void SetDataSource(object dataSource)
        {
            if (dataSource is VocabularyBookPageResult pageResult)
            {
                dgvBooks.DataSource = pageResult.Items;
            }
            else
            {
                dgvBooks.DataSource = dataSource;
            }
        }

        public void ClearDataSource()
        {
            dgvBooks.DataSource = null;
        }
    }
}