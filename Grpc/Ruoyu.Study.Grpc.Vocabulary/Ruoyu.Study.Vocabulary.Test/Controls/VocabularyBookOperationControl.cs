using System;
using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Forms;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookOperationControl : UserControl
    {
        // 当前选中的单词本，用于更新操作
        public VocabularyBookDto SelectedBook { get; set; }
        
        public VocabularyBookOperationControl()
        {
            InitializeComponent();
            ConfigureResponsiveLayout();
        }
        
        // 配置响应式布局
        private void ConfigureResponsiveLayout()
        {
            this.Dock = DockStyle.Fill;
            
            // 创建TableLayoutPanel作为按钮容器
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.Padding = new Padding(10);
            tableLayoutPanel.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            
            // 配置列样式 - 两列布局
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            
            // 配置行样式
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            
            // 将按钮添加到TableLayoutPanel
            int row = 0, col = 0;
            foreach (Control control in this.Controls)
            {
                if (control is Button button)
                {
                    this.Controls.Remove(control);
                    tableLayoutPanel.Controls.Add(button, col, row);
                    button.Dock = DockStyle.Fill;
                    
                    // 更新行列位置
                    col++;
                    if (col >= tableLayoutPanel.ColumnCount)
                    {
                        col = 0;
                        row++;
                    }
                }
            }
            
            // 将TableLayoutPanel添加到控件
            this.Controls.Add(tableLayoutPanel);
        }

        private void btnGetAllBooks_Click(object sender, System.EventArgs e)
        {
            // 通过事件委托将点击事件传递给主窗口处理 - 默认获取第一页，每页10条记录
            OnSearchBooksRequested?.Invoke(this, new SearchBooksEventArgs(string.Empty, 1, 10));
        }

        private void btnGetBook_Click(object sender, System.EventArgs e)
        {
            // 获取书本ID并通过事件委托传递给主窗口
            string bookId = txtBookIdForGet.Text.Trim();
            if (!string.IsNullOrEmpty(bookId))
            {
                OnGetBookRequested?.Invoke(this, new BookIdEventArgs(bookId));
            }
            else
            {
                MessageBox.Show("请输入有效的单词本ID", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnSearchBooks_Click(object sender, System.EventArgs e)
        {
            // 显示搜索单词本弹窗
            using (var searchForm = new VocabularyBookSearchForm())
            {
                // 显示模态对话框
                DialogResult result = searchForm.ShowDialog();
                
                // 如果用户确认搜索
                if (result == DialogResult.OK && searchForm.IsConfirmed)
                {
                    // 获取搜索条件和分页信息
                    string keyword = searchForm.Keyword;
                    int page = searchForm.Page;
                    int pageSize = searchForm.PageSize;
                    
                    // 验证分页参数
                    if (page < 1) page = 1;
                    if (pageSize < 1 || pageSize > 100) pageSize = 10;
                    
                    // 通过事件委托将搜索请求传递给主窗口
                    OnSearchBooksRequested?.Invoke(this, new SearchBooksEventArgs(keyword, page, pageSize));
                }
            }
        }
        
        private void btnAddBook_Click(object sender, System.EventArgs e)
        {
            // 显示添加单词本弹窗
            using (var editForm = new VocabularyBookEditForm("添加单词本"))
            {
                // 显示模态对话框
                if (editForm.ShowDialog() == DialogResult.OK && editForm.IsConfirmed)
                {
                    // 通过事件委托将添加请求传递给主窗口
                    OnAddBookRequested?.Invoke(this, new VocabularyBookEventArgs(editForm.Book));
                }
            }
        }
        
        private void btnUpdateBook_Click(object sender, System.EventArgs e)
        {
            // 检查是否已选择单词本
            if (SelectedBook == null)
            {
                MessageBox.Show("请先选择一个单词本进行更新", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            
            // 显示更新单词本弹窗
            using (var editForm = new VocabularyBookEditForm("更新单词本", SelectedBook))
            {
                // 显示模态对话框
                if (editForm.ShowDialog() == DialogResult.OK && editForm.IsConfirmed)
                {
                    // 通过事件委托将更新请求传递给主窗口
                    OnUpdateBookRequested?.Invoke(this, new VocabularyBookEventArgs(editForm.Book));
                }
            }
        }
        
        // 添加新事件用于添加和更新单词本
        public event System.EventHandler<VocabularyBookEventArgs> OnAddBookRequested = delegate { };
        public event System.EventHandler<VocabularyBookEventArgs> OnUpdateBookRequested = delegate { };
        
        // 定义事件用于与主窗口通信
        // 初始化事件为一个空委托，避免null检查
        public event System.EventHandler OnGetAllBooksRequested = delegate { };
        public event System.EventHandler<BookIdEventArgs> OnGetBookRequested = delegate { };
        public event System.EventHandler<SearchBooksEventArgs> OnSearchBooksRequested = delegate { };

        // 事件参数类
        public class BookIdEventArgs : System.EventArgs
        {
            public string BookId { get; }

            public BookIdEventArgs(string bookId)
            {
                BookId = bookId;
            }
        }

        public class SearchBooksEventArgs : System.EventArgs
        {
            public string Keyword { get; }
            public int Page { get; }
            public int Size { get; }

            public SearchBooksEventArgs(string keyword, int page, int size)
            {
                Keyword = keyword;
                Page = page;
                Size = size;
            }
        }
        
        // 事件参数类
        public class VocabularyBookEventArgs : System.EventArgs
        {
            public VocabularyBookDto Book { get; }
            
            public VocabularyBookEventArgs(VocabularyBookDto book)
            {
                Book = book;
            }
        }
    }
}