using System;
using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookOperationControl : UserControl
    {
        public VocabularyBookOperationControl()
        {
            InitializeComponent();
        }

        private void btnGetAllBooks_Click(object sender, System.EventArgs e)
        {
            // 通过事件委托将点击事件传递给主窗口处理
            OnGetAllBooksRequested?.Invoke(this, System.EventArgs.Empty);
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
            // 获取搜索条件并通过事件委托传递给主窗口
            string keyword = txtBookSearchKeyword.Text.Trim();
            int page = (int)nudBookSearchPage.Value;
            int size = (int)nudBookSearchSize.Value;

            OnSearchBooksRequested?.Invoke(this, new SearchBooksEventArgs(keyword, page, size));
        }
        
        private void btnAddBook_Click(object sender, System.EventArgs e)
        {
            // 创建一个示例单词本对象
            var book = new VocabularyBookDto
            {
                Id = Guid.NewGuid().ToString(),
                BookName = "新单词本",
                Description = "这是一个新创建的单词本"
            };
            
            // 通过事件委托将添加请求传递给主窗口
            OnAddBookRequested?.Invoke(this, new VocabularyBookEventArgs(book));
        }
        
        private void btnUpdateBook_Click(object sender, System.EventArgs e)
        {
            // 获取书本ID
            string bookId = txtBookIdForGet.Text.Trim();
            if (!string.IsNullOrEmpty(bookId))
            {
                // 创建一个示例单词本对象
                var book = new VocabularyBookDto
                {
                    Id = bookId,
                    BookName = "更新后的单词本",
                    Description = "这是一个更新后的单词本"
                };
                
                // 通过事件委托将更新请求传递给主窗口
                OnUpdateBookRequested?.Invoke(this, new VocabularyBookEventArgs(book));
            }
            else
            {
                MessageBox.Show("请输入有效的单词本ID", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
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