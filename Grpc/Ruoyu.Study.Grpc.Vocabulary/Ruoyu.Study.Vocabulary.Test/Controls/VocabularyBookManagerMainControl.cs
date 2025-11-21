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
            InitializeSubControls();
            WireUpEvents();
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

        private void InitializeSubControls()
        {
            // 将子控件添加到TableLayoutPanel中
            tableLayoutPanel.Controls.Add(bookOperationControl, 0, 0);
            tableLayoutPanel.Controls.Add(bookListControl, 0, 1);
            tableLayoutPanel.Controls.Add(bookDetailControl, 0, 2);
            
            // 设置子控件的Dock属性
            bookOperationControl.Dock = DockStyle.Fill;
            bookListControl.Dock = DockStyle.Fill;
            bookDetailControl.Dock = DockStyle.Fill;
            
            // 初始时详情区域为只读模式
            bookDetailControl.SetReadOnly(true);
        }

        private void WireUpEvents()
        {
            // 连接操作控件的事件
            if (bookOperationControl != null)
            {
                // GetAllBooks 不需要特殊处理参数
                bookOperationControl.OnGetAllBooksRequested += (sender, e) => OnGetAllBooksRequested?.Invoke(sender, e);
                
                // GetBook - 需要转换事件参数
                bookOperationControl.OnGetBookRequested += (sender, e) => 
                {
                    // 提取bookId并创建我们自己的BookIdEventArgs
                    var bookId = e.GetType().GetProperty("BookId")?.GetValue(e) as string;
                    if (!string.IsNullOrEmpty(bookId))
                    {
                        OnGetBookRequested?.Invoke(sender, new BookIdEventArgs(bookId));
                    }
                };
                
                // SearchBooks - 需要转换事件参数
                bookOperationControl.OnSearchBooksRequested += (sender, e) => 
                {
                    // 提取搜索参数并创建我们自己的SearchBooksEventArgs
                    var keyword = e.GetType().GetProperty("Keyword")?.GetValue(e) as string;
                    var page = Convert.ToInt32(e.GetType().GetProperty("Page")?.GetValue(e));
                    var size = Convert.ToInt32(e.GetType().GetProperty("Size")?.GetValue(e));
                    
                    OnSearchBooksRequested?.Invoke(sender, new SearchBooksEventArgs(keyword ?? "", page, size));
                };
                
                // AddBook - 需要转换事件参数
                bookOperationControl.OnAddBookRequested += (sender, e) => 
                {
                    // 提取book并创建我们自己的AddBookEventArgs
                    var book = e.GetType().GetProperty("Book")?.GetValue(e) as VocabularyBookDto;
                    if (book != null)
                    {
                        OnAddBookRequested?.Invoke(sender, new AddBookEventArgs(book));
                    }
                };
                
                // UpdateBook - 需要转换事件参数
                bookOperationControl.OnUpdateBookRequested += (sender, e) => 
                {
                    // 提取book并创建我们自己的UpdateBookEventArgs
                    var book = e.GetType().GetProperty("Book")?.GetValue(e) as VocabularyBookDto;
                    if (book != null)
                    {
                        OnUpdateBookRequested?.Invoke(sender, new UpdateBookEventArgs(book));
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
            if (selectedBook != null && bookDetailControl != null)
            {
                // 显示选中的单词本详情
                bookDetailControl.SetBookData(selectedBook);
                // 触发选中变更事件，供外部使用
                BookSelected?.Invoke(this, new BookSelectedEventArgs(selectedBook));
            }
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
                    break;
                case ViewMode.Detail:
                    // 显示详情，隐藏列表
                    bookListControl.Visible = false;
                    bookDetailControl.Visible = true;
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
        
        public BookIdEventArgs(string bookId)
        {
            BookId = bookId;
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