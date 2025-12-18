using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Controls;
using Ruoyu.Study.Vocabulary.Test.Forms;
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
        private readonly IGrpcClientFactory _grpcClientFactory;
        
        // 结果显示相关字段
        private TabPage? tabPageResult;
        
        // 单词本管理主控件在Designer.cs中定义

        public MainForm(
            VocabularyGrpcService.VocabularyGrpcServiceClient vocabularyClient,
            VocabularyBookGrpcService.VocabularyBookGrpcServiceClient vocabularyBookClient,
            ILogger<MainForm> logger,
            IGrpcClientFactory grpcClientFactory)
        {
            // 先赋值，确保_logger不为null
            _vocabularyClient = vocabularyClient;
            _vocabularyBookClient = vocabularyBookClient;
            _logger = logger;
            _grpcClientFactory = grpcClientFactory;
            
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
            // 初始化结果显示TabPage
            InitializeResultTab();
            
            // 重新组织所有TabPage的布局
            ReorganizeTabPageLayouts();
            
            // 初始化新的BookManager控件
            bookManager = new CtlBookManager(_grpcClientFactory);
            
            // 连接BookManager的事件到对应的处理方法
            bookManager.OnRefreshRequested += async (sender, e) => await HandleBookManagerRefreshAsync();
            bookManager.OnSearchBooksRequested += async (sender, e) => await HandleBookManagerSearchAsync(e.Keyword, e.Page, e.Size);
            
            // 初始化TabPage4的布局面板
            InitializeTabPage4Layout();
        }
        
        private void InitializeResultTab()
        {
            // 创建结果显示标签页
            tabPageResult = new TabPage("操作结果");
            
            // 创建RichTextBox用于显示结果
            rtbResult = new RichTextBox();
            rtbResult.Dock = DockStyle.Fill;
            rtbResult.ReadOnly = true;
            rtbResult.ScrollBars = RichTextBoxScrollBars.Both;
            rtbResult.WordWrap = false;
            rtbResult.Font = new System.Drawing.Font("Consolas", 10f);
            
            // 添加到标签页
            tabPageResult.Controls.Add(rtbResult);
            
            // 添加标签页到TabControl
            tabControl1.TabPages.Add(tabPageResult);
        }
        
        private void ReorganizeTabPageLayouts()
        {
            // 重新组织TabPage1（获取词汇）
            ReorganizeGetVocabularyLayout();
            
            // 重新组织TabPage2（搜索词汇）
            ReorganizeSearchVocabularyLayout();
            
            // 重新组织TabPage3（获取题目）
            ReorganizeGetQuestionLayout();
        }
        
        private void ReorganizeGetVocabularyLayout()
        {
            // 清空TabPage但保留原始控件引用
            var originalControls = new List<Control>();
            foreach (Control control in tabPage1.Controls)
            {   
                originalControls.Add(control);
            }
            tabPage1.Controls.Clear();
            
            // 创建表格布局面板
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.RowCount = 3;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tableLayoutPanel.Padding = new Padding(10);
            tableLayoutPanel.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            
            // 添加原始控件到表格布局
            tableLayoutPanel.Controls.Add(label2, 0, 0);
            tableLayoutPanel.Controls.Add(txtWordId, 1, 0);
            tableLayoutPanel.Controls.Add(label3, 0, 1);
            tableLayoutPanel.Controls.Add(txtBookId, 1, 1);
            tableLayoutPanel.Controls.Add(btnGetVocabulary, 0, 2);
            tableLayoutPanel.SetColumnSpan(btnGetVocabulary, 2);
            btnGetVocabulary.Anchor = AnchorStyles.Left;
            
            // 添加表格布局到tabPage1
            tabPage1.Controls.Add(tableLayoutPanel);
        }
        
        private void ReorganizeSearchVocabularyLayout()
        {
            // 清空TabPage但保留原始控件引用
            var originalControls = new List<Control>();
            foreach (Control control in tabPage2.Controls)
            {   
                originalControls.Add(control);
            }
            tabPage2.Controls.Clear();
            
            // 创建表格布局面板
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.RowCount = 4;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tableLayoutPanel.Padding = new Padding(10);
            tableLayoutPanel.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            
            // 添加关键词标签
            Label labelKeyword = new Label();
            labelKeyword.Text = "关键词: ";
            tableLayoutPanel.Controls.Add(labelKeyword, 0, 0);
            
            // 添加关键词输入框
            txtSearchKeyword.Dock = DockStyle.Fill;
            tableLayoutPanel.Controls.Add(txtSearchKeyword, 1, 0);
            
            // 添加页码标签
            Label labelPage = new Label();
            labelPage.Text = "页码: ";
            tableLayoutPanel.Controls.Add(labelPage, 0, 1);
            
            // 添加页码输入框
            nudSearchPage.Dock = DockStyle.Left;
            nudSearchPage.Width = 100;
            tableLayoutPanel.Controls.Add(nudSearchPage, 1, 1);
            
            // 添加每页大小标签
            Label labelSize = new Label();
            labelSize.Text = "每页大小: ";
            tableLayoutPanel.Controls.Add(labelSize, 0, 2);
            
            // 添加每页大小输入框
            nudSearchSize.Dock = DockStyle.Left;
            nudSearchSize.Width = 100;
            tableLayoutPanel.Controls.Add(nudSearchSize, 1, 2);
            
            // 添加按钮
            tableLayoutPanel.Controls.Add(btnSearchVocabulary, 0, 3);
            tableLayoutPanel.SetColumnSpan(btnSearchVocabulary, 2);
            btnSearchVocabulary.Anchor = AnchorStyles.Left;
            
            // 添加表格布局到tabPage2
            tabPage2.Controls.Add(tableLayoutPanel);
        }
        
        private void ReorganizeGetQuestionLayout()
        {
            // 清空TabPage但保留原始控件引用
            var originalControls = new List<Control>();
            foreach (Control control in tabPage3.Controls)
            {   
                originalControls.Add(control);
            }
            tabPage3.Controls.Clear();
            
            // 创建表格布局面板
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.RowCount = 5;
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tableLayoutPanel.Padding = new Padding(10);
            tableLayoutPanel.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            
            // 添加原始控件到表格布局
            tableLayoutPanel.Controls.Add(label4, 0, 0);
            tableLayoutPanel.Controls.Add(txtQuestionWordId, 1, 0);
            tableLayoutPanel.Controls.Add(label5, 0, 1);
            tableLayoutPanel.Controls.Add(txtQuestionBookId, 1, 1);
            tableLayoutPanel.Controls.Add(chkChineseToEnglish, 0, 2);
            tableLayoutPanel.SetColumnSpan(chkChineseToEnglish, 2);
            
            // 添加题目数量选择器
            Label labelQuestionCount = new Label();
            labelQuestionCount.Text = "题目数量：";
            
            NumericUpDown nudQuestionCount = new NumericUpDown();
            nudQuestionCount.Minimum = 1;
            nudQuestionCount.Maximum = 100;
            nudQuestionCount.Value = 10;
            nudQuestionCount.Width = 60;
            
            tableLayoutPanel.Controls.Add(labelQuestionCount, 0, 3);
            tableLayoutPanel.Controls.Add(nudQuestionCount, 1, 3);
            
            // 添加按钮
            tableLayoutPanel.Controls.Add(btnGetQuestion, 0, 4);
            tableLayoutPanel.SetColumnSpan(btnGetQuestion, 2);
            btnGetQuestion.Anchor = AnchorStyles.Left;
            
            // 保存nudQuestionCount以供后续使用
            this.Tag = nudQuestionCount;
            
            // 添加表格布局到tabPage3
            tabPage3.Controls.Add(tableLayoutPanel);
        }
        
        private void InitializeTabPage4Layout()
        {
            // 清除所有控件
            tabPage4.Controls.Clear();
            
            // 创建容器面板，为分页控件留出顶部空间
            Panel containerPanel = new Panel();
            containerPanel.Dock = DockStyle.Fill;
            containerPanel.Padding = new Padding(0, 10, 0, 0); // 顶部留出10像素空间
            
            // 添加BookManager控件到容器面板
            bookManager.Dock = DockStyle.Fill;
            containerPanel.Controls.Add(bookManager);
            
            // 将容器面板添加到tabPage4
            tabPage4.Controls.Add(containerPanel);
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

            _logger?.LogInformation("Testing Get vocabulary: WordId={WordId}, BookId={BookId}", wordId, bookId);
            txtStatus.Text = "正在获取词汇信息...";

            var request = new GetDetailRequest { WordId = wordId, BookId = bookId };
            var response = await _vocabularyClient.GetAsync(request);

            txtStatus.Text = $"获取词汇成功: {response.Word}";
            _logger?.LogInformation("Get vocabulary successful: Word={Word}, MeaningsCount={MeaningsCount}", 
                response.Word, response.Meanings.Count);

            // 显示结果
            string jsonResponse = JsonConvert.SerializeObject(response, Newtonsoft.Json.Formatting.Indented);
            ShowResult(jsonResponse, false);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Get vocabulary failed");
            ShowResult($"获取词汇失败: {ex.Message}", true);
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

            _logger?.LogInformation("Testing Search vocabulary: Keyword={Keyword}, Page={Page}, Size={Size}", 
                keyword, page, size);
            txtStatus.Text = "正在搜索词汇...";

            var request = new SearchRequest { Keyword = keyword, Page = page, Size = size };
            var response = await _vocabularyClient.SearchAsync(request);

            txtStatus.Text = $"搜索词汇成功: 找到 {response.TotalCount} 个结果，共 {response.TotalPage} 页";
            _logger?.LogInformation("Search vocabulary successful: TotalCount={TotalCount}, TotalPage={TotalPage}", 
                response.TotalCount, response.TotalPage);

            // 显示搜索结果
            string jsonSearchResponse = JsonConvert.SerializeObject(response, Newtonsoft.Json.Formatting.Indented);
            ShowResult(jsonSearchResponse, false);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Search vocabulary failed");
            ShowResult($"搜索词汇失败: {ex.Message}", true);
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

            _logger?.LogInformation("Testing GetQuestion: WordId={WordId}, BookId={BookId}, ChineseToEnglish={ChineseToEnglish}", 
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
            _logger?.LogInformation("GetQuestion successful: Word={Word}, OptionsCount={OptionsCount}", 
                response.Word, response.Options.Count);

            // 显示题目结果
            string jsonQuestionResponse = JsonConvert.SerializeObject(response, Newtonsoft.Json.Formatting.Indented);
            ShowResult(jsonQuestionResponse, false);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "GetQuestion failed");
            ShowResult($"获取题目失败: {ex.Message}", true);
            txtStatus.Text = "获取题目失败";
        }
    }

    #endregion

    #region 辅助方法
    
    // 更新单词本列表控件以显示获取的单词本信息
    private void UpdateVocabularyBookList(IEnumerable<VocabularyBookDto> books) {
        // BookManager控件会自动处理数据加载，这里不需要额外操作
    }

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
        // BookManager控件会自动处理数据加载
        
        await TestGetBookAsync(bookId);
    }

    private async Task HandleBookManagerRefreshAsync()
    {
        try
        {
            ShowStatus("正在刷新单词本数据...");
            
            // 获取所有单词本数据
            var result = await _vocabularyBookClient.GetAllAsync(new());
            
            // 设置数据到BookManager控件
            if (bookManager != null)
            {
                bookManager.SetBooksData(result.Books.ToList(), result.Books.Count);
            }
            
            ShowStatus("单词本数据刷新成功");
        }
        catch (Exception ex)
        {
            ShowStatus($"刷新单词本数据失败: {ex.Message}");
            MessageBox.Show($"刷新数据失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task HandleBookManagerSearchAsync(string keyword, int page, int size)
    {
        try
        {
            ShowStatus($"正在搜索单词本: {keyword}");
            
            // 搜索单词本
            var result = await _vocabularyBookClient.SearchAsync(new()
            {
                Keyword = keyword,
                Page = page,
                Size = size
            });
            
            // 设置数据到BookManager控件
            if (bookManager != null)
            {
                bookManager.SetBooksData(result.Items.ToList(), result.TotalCount);
            }
            
            ShowStatus($"搜索完成，找到 {result.TotalCount} 条记录");
        }
        catch (Exception ex)
        {
            ShowStatus($"搜索单词本失败: {ex.Message}");
            MessageBox.Show($"搜索失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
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
    
    // 更新单词本列表控件布局
    private void UpdateBookListControl()
    {
        // 使用新的主控件，不需要切换布局
        // 主控件内部会处理列表的显示
    }
    
    // 更新单词本详情控件布局
    private void UpdateBookDetailControl()
    {
        // 使用新的主控件，不需要切换布局
        // 主控件内部会处理详情的显示
    }
    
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
                ShowStatus("失败：请输入单词本ID");
                return;
            }

            // 使用服务客户端的方法参数类型推断
            var result = await _vocabularyBookClient.GetAsync(new() { Id = id });
            
            // 移除对SetBookDetail的调用，因为现在使用弹窗实现详情查看
            
            ShowStatus("成功：已获取单词本");
        }
        catch (Exception ex)
        {
            ShowStatus($"失败：获取单词本失败: {ex.Message}");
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
            
            // BookManager控件会自动处理数据加载
            
            ShowStatus("成功");
        }
        catch (Exception ex)
        {
            ShowStatus($"失败：搜索单词本失败: {ex.Message}");
        }
    }

    private async Task TestGetAllBooksAsync()
    {
        try
        {
            ShowStatus("正在获取所有单词本...");
            // 使用服务客户端的方法参数类型推断
            var result = await _vocabularyBookClient.GetAllAsync(new());
            
            // BookManager控件会自动处理数据加载
            
            ShowStatus("成功");
        }
        catch (Exception ex)
        {
            ShowStatus($"失败：获取所有单词本失败: {ex.Message}");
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
                ShowStatus("成功：单词本添加成功");
                // 添加成功后刷新列表
                await TestGetAllBooksAsync();
            }
            else
            {
                ShowStatus($"失败：单词本添加失败: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"失败：添加单词本失败: {ex.Message}");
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
                ShowStatus("成功：单词本更新成功");
                // 更新成功后刷新列表
                await TestGetAllBooksAsync();
            }
            else
            {
                ShowStatus($"失败：单词本更新失败: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"失败：更新单词本失败: {ex.Message}");
        }
    }

    private void ShowStatus(string status)
        {
            txtStatus.Text = status;
            _logger?.LogInformation(status);
            
            // 同时在结果区域显示状态信息
            if (rtbResult != null && !rtbResult.IsDisposed)
            {
                rtbResult.SelectionColor = Color.Blue;
                rtbResult.AppendText($"\n[状态] {status}");
                rtbResult.ScrollToCaret();
            }
        }

    private void ShowResult(string message, bool isError = false)
    {
        if (rtbResult != null && tabPageResult != null)
        {
            // 在结果区域显示消息
            rtbResult.Clear();
            if (isError)
            {
                rtbResult.SelectionColor = Color.Red;
            }
            else
            {
                rtbResult.SelectionColor = Color.Black;
            }
            rtbResult.AppendText(message);
            
            // 切换到结果标签页
            tabControl1.SelectedTab = tabPageResult;
        }
        else
        {
            // 如果结果控件还未初始化，使用MessageBox作为备用
            MessageBox.Show(message, isError ? "错误" : "信息");
        }
    }

    #endregion
    }
}
