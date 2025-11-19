using System.Windows.Forms;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookManager : UserControl
    {
        public VocabularyBookManager()
        {
            InitializeComponent();
        }

        private async void btnGetAllBooks_Click(object sender, System.EventArgs e)
        {
            // 通过事件委托将点击事件传递给主窗口处理
            OnGetAllBooksRequested?.Invoke(this, System.EventArgs.Empty);
        }

        private async void btnGetBook_Click(object sender, System.EventArgs e)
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

        private async void btnSearchBooks_Click(object sender, System.EventArgs e)
        {
            // 获取搜索条件并通过事件委托传递给主窗口
            string keyword = txtBookSearchKeyword.Text.Trim();
            int page = (int)nudBookSearchPage.Value;
            int size = (int)nudBookSearchSize.Value;

            OnSearchBooksRequested?.Invoke(this, new SearchBooksEventArgs(keyword, page, size));
        }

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
    }
}