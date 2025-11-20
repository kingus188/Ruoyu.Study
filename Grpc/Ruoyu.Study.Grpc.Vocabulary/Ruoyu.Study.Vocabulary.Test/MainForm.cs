using Microsoft.Extensions.Logging;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Controls;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;

namespace Ruoyu.Study.Grpc.Vocabulary.Test
{
    public partial class MainForm : Form
    {
        private readonly VocabularyGrpcService.VocabularyGrpcServiceClient _vocabularyClient;
        private readonly VocabularyBookGrpcService.VocabularyBookGrpcServiceClient _vocabularyBookClient;
        private readonly ILogger<MainForm>? _logger;

        public MainForm(
            VocabularyGrpcService.VocabularyGrpcServiceClient vocabularyClient,
            VocabularyBookGrpcService.VocabularyBookGrpcServiceClient vocabularyBookClient,
            ILogger<MainForm> logger)
        {
            // 先赋值，确保_logger不为null
            _vocabularyClient = vocabularyClient;
            _vocabularyBookClient = vocabularyBookClient;
            _logger = logger;
            
            try
            {
                _logger?.LogInformation("开始InitializeComponent");
                InitializeComponent();
                
                _logger?.LogInformation("开始初始化用户控件");
                // 初始化用户控件
                InitializeUserControls();
                
                txtStatus.Text = "客户端初始化成功";
                _logger?.LogInformation("gRPC clients initialized successfully");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "初始化MainForm时发生错误");
                // 输出到控制台以便在终端中看到
                Console.WriteLine($"初始化错误: {ex.Message}");
                Console.WriteLine($"堆栈跟踪: {ex.StackTrace}");
                throw; // 重新抛出异常
            }
        }
        
        private void InitializeUserControls()
        {
            // 初始化单词本管理控件
            vocabularyBookManager = new VocabularyBookManager();
            vocabularyBookManager.OnGetAllBooksRequested += async (sender, e) => await HandleGetAllBooksAsync();
            vocabularyBookManager.OnGetBookRequested += async (sender, e) => await HandleGetBookAsync(e.BookId);
            vocabularyBookManager.OnSearchBooksRequested += async (sender, e) => await HandleSearchBooksAsync(e.Keyword, e.Page, e.Size);
            vocabularyBookManager.OnAddBookRequested += async (sender, e) => await HandleAddBookAsync(e.Book);
            vocabularyBookManager.OnUpdateBookRequested += async (sender, e) => await HandleUpdateBookAsync(e.Book);
            
            // 设置单词本管理控件的停靠和位置
            vocabularyBookManager.Dock = DockStyle.Top;
            vocabularyBookManager.Height = 150; // 设置合适的高度
            
            // 将控件添加到tabPage4
            tabPage4.Controls.Add(vocabularyBookManager);
            
            // 初始化单词本列表控件
            vocabularyBookListControl = new VocabularyBookListControl();
            vocabularyBookListControl.Dock = DockStyle.Fill;
            
            // 初始化单词本详情控件
            vocabularyBookDetailControl = new VocabularyBookDetailControl();
            vocabularyBookDetailControl.Dock = DockStyle.Fill;
            
            // 初始化TabPage4的布局面板
            InitializeTabPage4Layout();
        }
        
        private void InitializeTabPage4Layout()
        {
            // 设置控件的层级关系和停靠
            vocabularyBookManager.Dock = DockStyle.Top;
            vocabularyBookManager.Height = 150;
            
            // 设置列表控件和详情控件的停靠
            vocabularyBookListControl.Dock = DockStyle.Fill;
            vocabularyBookDetailControl.Dock = DockStyle.Fill;
            
            // 添加控件到tabPage4
            tabPage4.Controls.Add(vocabularyBookDetailControl);
            tabPage4.Controls.Add(vocabularyBookListControl);
            tabPage4.Controls.Add(vocabularyBookManager);
            
            // 确保控件顺序正确
            vocabularyBookManager.BringToFront();
            
            // 初始时隐藏列表和详情控件
            vocabularyBookListControl.Visible = false;
            vocabularyBookDetailControl.Visible = false;
        }

    #region 词汇服务测试方法

    private async Task TestGetVocabularyAsync()
    {
        try
        {
            var wordId = txtWordId.Text;
            var bookId = txtBookId.Text;

            if (string.IsNullOrWhiteSpace(wordId) || string.IsNullOrWhiteSpace(bookId))
            {
                ShowMessageBox("请输入单词ID和单词本ID", "提示");
                return;
            }

            _logger.LogInformation("Testing Get vocabulary: WordId={WordId}, BookId={BookId}", wordId, bookId);
            txtStatus.Text = "正在获取词汇信息...";

            var request = new GetDetailRequest { WordId = wordId, BookId = bookId };
            var response = await _vocabularyClient.GetAsync(request);

            txtStatus.Text = $"获取词汇成功: {response.Word}";
            _logger.LogInformation("Get vocabulary successful: Word={Word}, MeaningsCount={MeaningsCount}", 
                response.Word, response.Meanings.Count);

            // 显示结果
            DisplayVocabularyResponse(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get vocabulary failed");
            ShowMessageBox($"获取词汇失败: {ex.Message}", "错误");
            txtStatus.Text = "获取词汇失败";
        }
    }

    private async Task TestSearchVocabularyAsync()
    {
        try
        {
            var keyword = txtSearchKeyword.Text;
            var page = (int)nudSearchPage.Value;
            var size = (int)nudSearchSize.Value;

            _logger.LogInformation("Testing Search vocabulary: Keyword={Keyword}, Page={Page}, Size={Size}", 
                keyword, page, size);
            txtStatus.Text = "正在搜索词汇...";

            var request = new SearchRequest { Keyword = keyword, Page = page, Size = size };
            var response = await _vocabularyClient.SearchAsync(request);

            txtStatus.Text = $"搜索词汇成功: 找到 {response.TotalCount} 个结果，共 {response.TotalPage} 页";
            _logger.LogInformation("Search vocabulary successful: TotalCount={TotalCount}, TotalPage={TotalPage}", 
                response.TotalCount, response.TotalPage);

            // 显示搜索结果
            DisplaySearchResults(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search vocabulary failed");
            ShowMessageBox($"搜索词汇失败: {ex.Message}", "错误");
            txtStatus.Text = "搜索词汇失败";
        }
    }

    private async Task TestGetQuestionAsync()
    {
        try
        {
            var wordId = txtQuestionWordId.Text;
            var bookId = txtQuestionBookId.Text;
            var chineseToEnglish = chkChineseToEnglish.Checked;

            if (string.IsNullOrWhiteSpace(wordId) || string.IsNullOrWhiteSpace(bookId))
            {
                ShowMessageBox("请输入单词ID和单词本ID", "提示");
                return;
            }

            _logger.LogInformation("Testing GetQuestion: WordId={WordId}, BookId={BookId}, ChineseToEnglish={ChineseToEnglish}", 
                wordId, bookId, chineseToEnglish);
            txtStatus.Text = "正在获取题目...";

            var request = new GetQuestionRequest 
            { 
                WordId = wordId, 
                BookId = bookId,
                ChineseToEnglish = chineseToEnglish 
            };
            var response = await _vocabularyClient.GetQuestionAsync(request);

            txtStatus.Text = "获取题目成功";
            _logger.LogInformation("GetQuestion successful: Word={Word}, OptionsCount={OptionsCount}", 
                response.Word, response.Options.Count);

            // 显示题目结果
            DisplayQuestionResponse(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetQuestion failed");
            ShowMessageBox($"获取题目失败: {ex.Message}", "错误");
            txtStatus.Text = "获取题目失败";
        }
    }

    #endregion

    #region 辅助方法

    private void DisplayVocabularyResponse(VocabularyDto vocabulary)
    {
        rtbResult.Clear();
        rtbResult.AppendText($"ID: {vocabulary.Id}\n");
        rtbResult.AppendText($"单词: {vocabulary.Word}\n");
        rtbResult.AppendText($"音标: {vocabulary.Phonetic}\n");
        rtbResult.AppendText("释义:\n");

        foreach (var meaning in vocabulary.Meanings)
        {
            rtbResult.AppendText($"  - [{meaning.PartOfSpeech}] {meaning.Meaning}\n");
            if (!string.IsNullOrWhiteSpace(meaning.Example))
            {
                rtbResult.AppendText($"    例句: {meaning.Example}\n");
            }
        }
    }

    private void DisplaySearchResults(VocabularyPageResult result)
    {
        rtbResult.Clear();
        rtbResult.AppendText($"总记录数: {result.TotalCount}\n");
        rtbResult.AppendText($"总页数: {result.TotalPage}\n");
        rtbResult.AppendText("\n搜索结果:\n");

        foreach (var vocabulary in result.Items)
        {
            rtbResult.AppendText($"- {vocabulary.Word}");
            if (!string.IsNullOrWhiteSpace(vocabulary.Phonetic))
            {
                rtbResult.AppendText($" [{vocabulary.Phonetic}]");
            }
            rtbResult.AppendText("\n");
            if (vocabulary.Meanings.Count > 0)
            {
                var firstMeaning = vocabulary.Meanings[0];
                rtbResult.AppendText($"  释义: {firstMeaning.Meaning}\n");
            }
        }
    }

    private void DisplayQuestionResponse(QuestionResponse question)
    {
        rtbResult.Clear();
        rtbResult.AppendText($"题目: {question.Word}\n\n");
        rtbResult.AppendText("选项:\n");

        foreach (var option in question.Options)
        {
            var correctMark = option.IsCorrect ? " [正确答案]" : "";
            rtbResult.AppendText($"- {option.Meaning}{correctMark}\n");
        }
    }

    private void ShowMessageBox(string message, string title)
    {
        MessageBox.Show(message, title, MessageBoxButtons.OK, 
            title == "错误" ? MessageBoxIcon.Error : MessageBoxIcon.Information);
    }

    #endregion

    #region 事件处理程序

    private void btnGetVocabulary_Click(object sender, EventArgs e)
    {
        _ = TestGetVocabularyAsync();
    }

    private void btnSearchVocabulary_Click(object sender, EventArgs e)
    {
        _ = TestSearchVocabularyAsync();
    }

    private void btnGetQuestion_Click(object sender, EventArgs e)
    {
        _ = TestGetQuestionAsync();
    }
    
    #region 单词本管理事件处理
    
    private async Task HandleGetAllBooksAsync()
    {
        await TestGetAllBooksAsync();
    }
    
    private async Task HandleGetBookAsync(string bookId)
    {
        // 保存当前bookId以便在TestGetBookAsync中使用
        if (tabPage4.Controls.Contains(vocabularyBookDetailControl))
        {
            vocabularyBookDetailControl.ClearData();
        }
        
        await TestGetBookAsync(bookId);
    }
    
    private async Task HandleSearchBooksAsync(string keyword, int page, int size)
    {
        await TestSearchBooksAsync(keyword, page, size);
    }
    
    private async Task HandleAddBookAsync(VocabularyBookDto book)
    {
        await TestAddBookAsync(book);
    }
    
    private async Task HandleUpdateBookAsync(VocabularyBookDto book)
    {
        await TestUpdateBookAsync(book);
    }
    
    #endregion

    #endregion

    #region Book Test Methods
    
    private async Task TestGetBookAsync()
    {
        await TestGetBookAsync(string.Empty);
    }
    
    private async Task TestGetBookAsync(string bookId)
    {
        try
        {
            ShowStatus("正在获取单词本...");
            var id = string.IsNullOrEmpty(bookId) ? "" : bookId;
            if (string.IsNullOrEmpty(id))
            {
                ShowResult("请输入单词本ID");
                ShowStatus("失败");
                return;
            }

            // 使用服务客户端的方法参数类型推断
            var result = await _vocabularyBookClient.GetAsync(new() { Id = id });
            
            // 在详情控件中显示数据
            vocabularyBookDetailControl.SetBookData(result);
            
            // 设置详情控件的Dock和位置，确保它不会覆盖vocabularyBookManager
            vocabularyBookDetailControl.Dock = DockStyle.Fill;
            
            // 移除列表控件（如果存在），但保留vocabularyBookManager
            if (tabPage4.Controls.Contains(vocabularyBookListControl))
            {
                tabPage4.Controls.Remove(vocabularyBookListControl);
            }
            
            // 如果tabPage4中没有详情控件，则添加它
            if (!tabPage4.Controls.Contains(vocabularyBookDetailControl))
            {
                tabPage4.Controls.Add(vocabularyBookDetailControl);
            }
            
            // 确保vocabularyBookManager始终在最顶部
            vocabularyBookManager.BringToFront();
            
            ShowResult(JsonConvert.SerializeObject(result, Formatting.Indented));
            ShowStatus("成功");
        }
        catch (Exception ex)
        {
            ShowResult($"获取单词本失败: {ex.Message}");
            ShowStatus("失败");
        }
    }

    private async Task TestSearchBooksAsync()
    {
        await TestSearchBooksAsync(string.Empty, 1, 10);
    }
    
    private async Task TestSearchBooksAsync(string keyword, int page, int size)
    {
        try
        {
            ShowStatus("正在搜索单词本...");
            var searchKeyword = string.IsNullOrEmpty(keyword) ? "" : keyword;
            
            // 使用服务客户端的方法参数类型推断
            var result = await _vocabularyBookClient.SearchAsync(new()
            {
                Keyword = searchKeyword,
                Page = page,
                Size = size
            });
            
            // 在列表控件中显示数据
            vocabularyBookListControl.SetDataSource(result);
            
            // 设置列表控件的Dock和位置，确保它不会覆盖vocabularyBookManager
            vocabularyBookListControl.Dock = DockStyle.Fill;
            
            // 移除详情控件（如果存在），但保留vocabularyBookManager
            if (tabPage4.Controls.Contains(vocabularyBookDetailControl))
            {
                tabPage4.Controls.Remove(vocabularyBookDetailControl);
            }
            
            // 如果tabPage4中没有列表控件，则添加它
            if (!tabPage4.Controls.Contains(vocabularyBookListControl))
            {
                tabPage4.Controls.Add(vocabularyBookListControl);
            }
            
            // 确保vocabularyBookManager始终在最顶部
            vocabularyBookManager.BringToFront();
            
            ShowResult(JsonConvert.SerializeObject(result, Formatting.Indented));
            ShowStatus("成功");
        }
        catch (Exception ex)
        {
            ShowResult($"搜索单词本失败: {ex.Message}");
            ShowStatus("失败");
        }
    }

    private async Task TestGetAllBooksAsync()
    {
        try
        {
            ShowStatus("正在获取所有单词本...");
            // 使用服务客户端的方法参数类型推断
            var result = await _vocabularyBookClient.GetAllAsync(new());
            
            // 在列表控件中显示数据
            vocabularyBookListControl.SetDataSource(result);
            
            // 显示列表控件
            vocabularyBookListControl.Visible = true;
            vocabularyBookDetailControl.Visible = false;
            
            // 确保控件层级正确
            vocabularyBookListControl.BringToFront();
            vocabularyBookManager.BringToFront();
            
            ShowResult(JsonConvert.SerializeObject(result, Formatting.Indented));
            ShowStatus("成功");
        }
        catch (Exception ex)
        {
            ShowResult($"获取所有单词本失败: {ex.Message}");
            ShowStatus("失败");
        }
    }
    
    // 添加单词本的方法
    private async Task TestAddBookAsync(VocabularyBookDto bookDto)
    {
        try
        {
            ShowStatus("正在添加单词本...");
            
            var result = await _vocabularyBookClient.AddAsync(bookDto);
            
            if (result.Success)
            {
                ShowResult("单词本添加成功");
                ShowStatus("成功");
                // 添加成功后刷新列表
                await TestGetAllBooksAsync();
            }
            else
            {
                ShowResult($"单词本添加失败: {result.ErrorMessage}");
                ShowStatus("失败");
            }
        }
        catch (Exception ex)
        {
            ShowResult($"添加单词本失败: {ex.Message}");
            ShowStatus("失败");
        }
    }
    
    // 更新单词本的方法
    private async Task TestUpdateBookAsync(VocabularyBookDto bookDto)
    {
        try
        {
            ShowStatus("正在更新单词本...");
            
            var result = await _vocabularyBookClient.UpdateAsync(bookDto);
            
            if (result.Success)
            {
                ShowResult("单词本更新成功");
                ShowStatus("成功");
                // 更新成功后刷新列表
                await TestGetAllBooksAsync();
            }
            else
            {
                ShowResult($"单词本更新失败: {result.ErrorMessage}");
                ShowStatus("失败");
            }
        }
        catch (Exception ex)
        {
            ShowResult($"更新单词本失败: {ex.Message}");
            ShowStatus("失败");
        }
    }

    private void ShowStatus(string status)
    {
        txtStatus.Text = status;
    }

    private void ShowResult(string result)
    {
        rtbResult.Clear();
        rtbResult.Text = result;
    }

    #endregion
    }
}
