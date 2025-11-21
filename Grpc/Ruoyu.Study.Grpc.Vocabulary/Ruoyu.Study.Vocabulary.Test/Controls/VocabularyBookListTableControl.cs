using System.Collections.Generic;
using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookListTableControl : UserControl
    {
        public VocabularyBookListTableControl()
        {
            InitializeComponent();
            InitializeDataGridView();
            // 注册内部事件处理方法到DataGridView的SelectionChanged事件
            dgvBooks.SelectionChanged += dgvBooks_SelectionChanged;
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

        public void SetDataSource(IEnumerable<VocabularyBookDto> books)
        {
            if (books != null)
            {
                dgvBooks.DataSource = null;
                dgvBooks.DataSource = new List<VocabularyBookDto>(books);
            }
            else
            {
                dgvBooks.DataSource = null;
            }
        }

        public void ClearDataSource()
        {
            dgvBooks.DataSource = null;
        }

        // 选中行改变事件
        public event EventHandler SelectionChanged;

        // 内部处理DataGridView的SelectionChanged事件
        private void dgvBooks_SelectionChanged(object sender, EventArgs e)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        // 获取选中的单词本
        public VocabularyBookDto GetSelectedBook()
        {
            if (dgvBooks.SelectedRows.Count > 0)
            {
                return dgvBooks.SelectedRows[0].DataBoundItem as VocabularyBookDto;
            }
            return null;
        }
    }
}