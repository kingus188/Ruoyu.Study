using System; using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;
// 使用Protobuf生成的命名空间

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookManagerMainControl : UserControl
    {
        // 视图模式枚举
        public enum ViewMode
        {
            List,
            Detail
        }
        
        public VocabularyBookManagerMainControl()
        {
            InitializeComponent();
            // 初始化列表控件
            bookListControl = new VocabularyBookListTableControl();
            // 配置响应式布局
            ConfigureResponsiveLayout();
            WireUpEvents();
            // 不再需要设置视图模式，因为现在只显示DataGridView
        }

        // 添加查询所有单词本按钮
        private Button btnGetAllBooks;
        
        private void ConfigureResponsiveLayout()
        {
            // 确保控件填满整个空间
            this.Dock = DockStyle.Fill;
            
            // 创建一个新的TableLayoutPanel来组织所有控件
            TableLayoutPanel mainLayoutPanel = new TableLayoutPanel();
            mainLayoutPanel.Dock = DockStyle.Fill;
            
            // 配置行样式
            mainLayoutPanel.RowStyles.Clear();
            // 第一行：查询按钮区域（固定高度）
            mainLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            // 第二行：列表和分页区域（自动填充剩余空间）
            mainLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            
            // 配置列样式
            mainLayoutPanel.ColumnStyles.Clear();
            mainLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            
            // 创建一个按钮面板来组织查询按钮
            Panel buttonPanel = new Panel();
            buttonPanel.Dock = DockStyle.Fill;
            buttonPanel.Padding = new Padding(5, 5, 5, 5);
            
            // 添加查询所有单词本按钮
            btnGetAllBooks = new Button();
            btnGetAllBooks.Text = "查询所有单词本";
            btnGetAllBooks.Width = 150;
            btnGetAllBooks.Height = 30;
            btnGetAllBooks.Location = new Point(5, 10);
            btnGetAllBooks.Anchor = AnchorStyles.Left;
            btnGetAllBooks.Name = "btnGetAllBooks";
            btnGetAllBooks.Click += BtnGetAllBooks_Click;
            buttonPanel.Controls.Add(btnGetAllBooks);
            
            // 将按钮面板添加到主布局的第一行
            mainLayoutPanel.Controls.Add(buttonPanel, 0, 0);
            
            // 添加列表控件（包含分页信息）
            if (bookListControl != null)
            {
                bookListControl.Dock = DockStyle.Fill;
                mainLayoutPanel.Controls.Add(bookListControl, 0, 1);
            }
            
            // 清除当前控件并添加新的布局
            this.Controls.Clear();
            this.Controls.Add(mainLayoutPanel);
            
            // 添加大小改变事件处理
            this.SizeChanged += OnSizeChanged;
        }
        
        private void OnSizeChanged(object? sender, EventArgs e)
        {
            // 确保控件在大小改变时正确显示
            // 刷新TableLayoutPanel布局
            tableLayoutPanel.Refresh();
        }

        // 移除详情数据设置方法，因为不再使用详情视图
        
        
        // 设置单词本列表数据源（支持分页结果）
        public void SetBookListDataSource(VocabularyBookPageResult pageResult)
        {            
            if (pageResult != null && bookListControl != null)
            {                
                // 传递分页数据，目前只使用Items和TotalCount属性
                // 根据编译错误，VocabularyBookPageResult类型没有CurrentPage和PageSize属性
                bookListControl.SetBooks(
                    pageResult.Items,
                    pageResult.TotalCount,
                    1, // 默认第1页
                    10 // 默认页大小10
                );
            }
        }
        
        // 设置单词本列表数据源（支持全部结果）
        public void SetBookListDataSource(VocabularyBookDtoList booksList)
        {            
            if (booksList != null && bookListControl != null)
            {
                // 直接传递booksList.Books集合
                bookListControl.SetDataSource(booksList.Books);
            }
        }

        private void WireUpEvents()
        {            
            // 只连接列表控件的事件
            if (bookListControl != null)
            {
                // 修复SelectionChanged事件类型不匹配问题，直接使用方法引用
                bookListControl.SelectionChanged += OnBookSelectionChanged;
            }
        }
        
        // 查询所有单词本按钮点击事件
        private void BtnGetAllBooks_Click(object sender, EventArgs e)
        {            
            OnGetAllBooksRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnBookSelectionChanged(object? sender, EventArgs e)
        {            
            var selectedBook = bookListControl.GetSelectedBook();
            if (selectedBook != null)
            {
                // 触发选中变更事件，供外部使用
                BookSelected?.Invoke(this, new BookSelectedEventArgs(selectedBook));
            }
        }

        // 设置搜索结果数据（支持分页）
        public void SetSearchResults(IEnumerable<VocabularyBookDto> books, int totalCount, int currentPage, int pageSize)
        {            
            // 显示搜索结果到列表
            if (bookListControl != null)
            {
                bookListControl.SetBooks(books, totalCount, currentPage, pageSize);
            }
        }
        
        // 刷新单词本列表
        public void RefreshBookList(int page = 1, int pageSize = 10)
        {
            // 触发搜索事件，获取最新的单词本列表
            OnSearchBooksRequested?.Invoke(this, new SearchBooksEventArgs(string.Empty, page, pageSize));
        }
        
        // 公共方法，供外部使用
        public void SetBooksDataSource(IEnumerable<VocabularyBookDto> books)
        {
            bookListControl?.SetDataSource(books);
        }

        public void ClearAllData()
        {            
            bookListControl?.ClearDataSource();
        }
        
        // 移除视图模式设置，因为现在只显示DataGridView列表
        

        // 公共事件，供外部订阅
        public event EventHandler OnGetAllBooksRequested;
        public event EventHandler<BookIdEventArgs> OnGetBookRequested;
        public event EventHandler<SearchBooksEventArgs> OnSearchBooksRequested;
        public event EventHandler<AddBookEventArgs> OnAddBookRequested;
        public event EventHandler<UpdateBookEventArgs> OnUpdateBookRequested;
        public event EventHandler<BookSelectedEventArgs> BookSelected;
    }

    // 事件参数类，用于传递选中的单词本
    public class BookSelectedEventArgs : EventArgs
    {
        public VocabularyBookDto Book { get; }
        
        public BookSelectedEventArgs(VocabularyBookDto book)
        {
            Book = book;
        }
    }
    
    // 事件参数类
    public class BookIdEventArgs : EventArgs
    {
        public string BookId { get; }
        public int Page { get; }
        public int PageSize { get; }
        
        public BookIdEventArgs(string bookId, int page = 1, int pageSize = 10)
        {
            BookId = bookId;
            Page = page;
            PageSize = pageSize;
        }
    }
    
    public class SearchBooksEventArgs : EventArgs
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
    
    public class AddBookEventArgs : EventArgs
    {
        public VocabularyBookDto Book { get; }
        
        public AddBookEventArgs(VocabularyBookDto book)
        {
            Book = book;
        }
    }
    
    public class UpdateBookEventArgs : EventArgs
    {
        public VocabularyBookDto Book { get; }
        
        public UpdateBookEventArgs(VocabularyBookDto book)
        {
            Book = book;
        }
    }
}