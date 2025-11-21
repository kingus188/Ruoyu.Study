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
            // 配置响应式布局
            ConfigureResponsiveLayout();
            WireUpEvents();
            SetViewMode(ViewMode.List); // 默认显示列表
        }

        private void ConfigureResponsiveLayout()
        {
            // 确保TableLayoutPanel填满整个控件
            this.Dock = DockStyle.Fill;
            tableLayoutPanel.Dock = DockStyle.Fill;
            
            // 配置行样式以支持响应式布局
            tableLayoutPanel.RowStyles.Clear();
            // 操作控件行 - 固定高度
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            // 列表控件行 - 比例填充，初始为100%
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            // 详情控件行 - 比例填充，初始为0%
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 0F));
            
            // 配置列样式 - 填充整个宽度
            tableLayoutPanel.ColumnStyles.Clear();
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            
            // 将控件添加到TableLayoutPanel
            if (bookOperationControl != null)
            {
                bookOperationControl.Dock = DockStyle.Fill;
                tableLayoutPanel.Controls.Add(bookOperationControl, 0, 0);
            }
            
            if (bookListControl != null)
            {
                bookListControl.Dock = DockStyle.Fill;
                tableLayoutPanel.Controls.Add(bookListControl, 0, 1);
            }
            
            if (bookDetailControl != null)
            {
                bookDetailControl.Dock = DockStyle.Fill;
                tableLayoutPanel.Controls.Add(bookDetailControl, 0, 2);
                // 初始时详情区域为只读模式
                bookDetailControl.SetReadOnly(true);
            }
            
            // 添加大小改变事件处理
            this.SizeChanged += OnSizeChanged;
        }
        
        private void OnSizeChanged(object? sender, EventArgs e)
        {
            // 确保控件在大小改变时正确显示
            // 刷新TableLayoutPanel布局
            tableLayoutPanel.Refresh();
        }

        // 设置单词本详情数据
        public void SetBookDetail(VocabularyBookDto book)
        {
            if (book != null && bookDetailControl != null)
            {
                bookDetailControl.SetBookData(book);
                // 确保显示详情视图
                SetViewMode(ViewMode.Detail);
            }
        }
        
        // 设置单词本列表数据源（支持分页结果）
        public void SetBookListDataSource(VocabularyBookPageResult pageResult)
        {
            if (pageResult != null && bookListControl != null)
            {
                // 传递Items集合作为数据源
                bookListControl.SetDataSource(pageResult.Items);
                // 确保显示列表视图
                SetViewMode(ViewMode.List);
            }
        }
        
        // 设置单词本列表数据源（支持全部结果）
        public void SetBookListDataSource(VocabularyBookDtoList booksList)
        {
            if (booksList != null && bookListControl != null)
            {
                // 直接传递booksList.Books集合
                bookListControl.SetDataSource(booksList.Books);
                // 确保显示列表视图
                SetViewMode(ViewMode.List);
            }
        }

        private void WireUpEvents()
        {
            // 连接操作控件的事件
            if (bookOperationControl != null)
            {
                // GetAllBooks - 使用搜索事件并设置默认分页参数
                bookOperationControl.OnGetAllBooksRequested += (sender, e) => 
                {
                    // 使用搜索事件获取全部单词本，设置默认分页参数
                    OnSearchBooksRequested?.Invoke(sender, new SearchBooksEventArgs(string.Empty, 1, 10));
                };
                
                // GetBook - 需要转换事件参数，支持分页
                bookOperationControl.OnGetBookRequested += (sender, e) => 
                {
                    // 提取bookId和分页参数
                    var bookId = e.GetType().GetProperty("BookId")?.GetValue(e) as string;
                    int page = 1;
                    int pageSize = 10;
                    
                    try
                    {
                        page = Convert.ToInt32(e.GetType().GetProperty("Page")?.GetValue(e) ?? 1);
                        pageSize = Convert.ToInt32(e.GetType().GetProperty("PageSize")?.GetValue(e) ?? 10);
                    }
                    catch { }
                    
                    if (!string.IsNullOrEmpty(bookId))
                    {
                        // 获取单个单词本
                        OnGetBookRequested?.Invoke(sender, new BookIdEventArgs(bookId, page, pageSize));
                    }
                    else
                    {
                        // 如果没有指定ID，则获取全部（带分页）
                        OnSearchBooksRequested?.Invoke(sender, new SearchBooksEventArgs(string.Empty, page, pageSize));
                    }
                };
                
                // SearchBooks - 适配新的弹窗交互
                bookOperationControl.OnSearchBooksRequested += (sender, e) => 
                {
                    // 提取搜索参数并创建我们自己的SearchBooksEventArgs
                    string keyword = string.Empty;
                    int page = 1;
                    int size = 10;
                    
                    try
                    {
                        keyword = e.GetType().GetProperty("Keyword")?.GetValue(e) as string ?? string.Empty;
                        page = Convert.ToInt32(e.GetType().GetProperty("Page")?.GetValue(e) ?? 1);
                        size = Convert.ToInt32(e.GetType().GetProperty("Size")?.GetValue(e) ?? 10);
                    }
                    catch { }
                    
                    // 验证参数
                    if (page < 1) page = 1;
                    if (size < 1 || size > 100) size = 10;
                    
                    OnSearchBooksRequested?.Invoke(sender, new SearchBooksEventArgs(keyword, page, size));
                };
                
                // AddBook - 适配新的弹窗交互
                bookOperationControl.OnAddBookRequested += (sender, e) => 
                {
                    // 提取book并创建我们自己的AddBookEventArgs
                    var book = e.GetType().GetProperty("Book")?.GetValue(e) as VocabularyBookDto;
                    if (book != null)
                    {
                        OnAddBookRequested?.Invoke(sender, new AddBookEventArgs(book));
                        // 添加成功后刷新列表
                        RefreshBookList();
                    }
                };
                
                // UpdateBook - 适配新的弹窗交互
                bookOperationControl.OnUpdateBookRequested += (sender, e) => 
                {
                    // 提取book并创建我们自己的UpdateBookEventArgs
                    var book = e.GetType().GetProperty("Book")?.GetValue(e) as VocabularyBookDto;
                    if (book != null)
                    {
                        OnUpdateBookRequested?.Invoke(sender, new UpdateBookEventArgs(book));
                        // 更新成功后刷新列表
                        RefreshBookList();
                    }
                };
            }
            
            // 连接列表控件的事件
            if (bookListControl != null)
            {
                // 修复SelectionChanged事件类型不匹配问题，直接使用方法引用
                bookListControl.SelectionChanged += OnBookSelectionChanged;
            }
        }

        private void OnBookSelectionChanged(object? sender, EventArgs e)
        {
            var selectedBook = bookListControl.GetSelectedBook();
            if (selectedBook != null)
            {
                // 显示选中的单词本详情
                if (bookDetailControl != null)
                {
                    bookDetailControl.SetBookData(selectedBook);
                }
                
                // 将选中的单词本传递给操作控件
                if (bookOperationControl != null)
                {
                    bookOperationControl.SelectedBook = selectedBook;
                }
                
                // 触发选中变更事件，供外部使用
                BookSelected?.Invoke(this, new BookSelectedEventArgs(selectedBook));
            }
        }

        // 设置搜索结果数据（支持分页）
        public void SetSearchResults(IEnumerable<VocabularyBookDto> books, int totalCount, int currentPage, int pageSize)
        {
            // 确保处于列表视图模式
            SetViewMode(ViewMode.List);
            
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
            bookDetailControl?.ClearData();
        }

        public VocabularyBookDto GetCurrentBookDetail()
        {
            return bookDetailControl.GetBookData();
        }

        public void SetDetailReadOnly(bool readOnly)
        {
            bookDetailControl.SetReadOnly(readOnly);
        }
        
        // 设置视图模式（显示列表或详情）
        public void SetViewMode(ViewMode mode)
        {
            switch (mode)
            {
                case ViewMode.List:
                    // 显示列表，隐藏详情
                    bookListControl.Visible = true;
                    bookDetailControl.Visible = false;
                    // 确保列表控件占据所有可用空间
                    tableLayoutPanel.RowStyles[1].Height = 100F;
                    tableLayoutPanel.RowStyles[2].Height = 0F;
                    break;
                case ViewMode.Detail:
                    // 显示详情，隐藏列表
                    bookListControl.Visible = false;
                    bookDetailControl.Visible = true;
                    // 确保详情控件占据所有可用空间
                    tableLayoutPanel.RowStyles[1].Height = 0F;
                    tableLayoutPanel.RowStyles[2].Height = 100F;
                    break;
            }
        }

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