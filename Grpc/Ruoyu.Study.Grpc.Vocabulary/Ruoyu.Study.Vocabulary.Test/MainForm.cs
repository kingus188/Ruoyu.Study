using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Controls;

namespace Ruoyu.Study.Grpc.Vocabulary.Test;

public partial class MainForm : Form
{
    private readonly VocabularyGrpcService.VocabularyGrpcServiceClient _vocabularyClient;
    private readonly VocabularyBookGrpcService.VocabularyBookGrpcServiceClient _vocabularyBookClient;
    private readonly ILogger<MainForm>? _logger;
    private readonly IGrpcClientFactory _grpcClientFactory;

    // 结果显示相关字段
    private CtlBookManager? bookManager;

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
        // 初始化新的BookManager控件
        bookManager = new CtlBookManager(_grpcClientFactory);

        // 连接BookManager的事件到对应的处理方法
        bookManager.OnRefreshRequested += async (sender, e) => await HandleBookManagerRefreshAsync();
        bookManager.OnSearchBooksRequested += async (sender, e) => await HandleBookManagerSearchAsync(e.Keyword, e.Page, e.Size);

        // 初始化单词本管理页面布局
        InitializeBookManagerLayout();

        // 加载单词本列表到下拉框
        LoadBooksToList();
    }

    private void InitializeBookManagerLayout()
    {
        // 将BookManager控件添加到tabPage1
        bookManager.Dock = DockStyle.Fill;
        tabPage1.Controls.Add(bookManager);
    }

    private async void LoadBooksToList()
    {
        try
        {
            ShowStatus("正在加载单词本列表...");
            
            // 调用gRPC服务获取所有单词本
            var response = await _vocabularyBookClient.GetAllAsync(new Google.Protobuf.WellKnownTypes.Empty());
            
            // 清空下拉框并添加数据
            cmbBookId.Items.Clear();
            foreach (var book in response.Books)
            {
                cmbBookId.Items.Add(new { Id = book.Id, Name = book.BookName });
            }
            
            // 设置显示的文本和值
            cmbBookId.DisplayMember = "Name";
            cmbBookId.ValueMember = "Id";
            
            // 默认选中第一个单词本
            if (cmbBookId.Items.Count > 0)
            {
                cmbBookId.SelectedIndex = 0;
            }
            
            ShowStatus("单词本列表加载完成");
        } catch (Exception ex)
        {
            ShowStatus("加载单词本列表失败: " + ex.Message);
            MessageBox.Show("加载单词本列表失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    #region 单词本管理事件处理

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

    #endregion

    #region 辅助方法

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

    private async void btnAddOrUpdateWord_Click(object sender, EventArgs e)
    {
        try
        {
            // 验证必填字段
            if (string.IsNullOrWhiteSpace(txtWord.Text))
            {
                MessageBox.Show("请输入单词拼写", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtMeaning.Text))
            {
                MessageBox.Show("请输入单词词义", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtPartOfSpeech.Text))
            {
                MessageBox.Show("请输入单词词性", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (cmbBookId.SelectedItem == null)
            {
                MessageBox.Show("请选择单词本", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // 获取选中的单词本ID
            var selectedBook = cmbBookId.SelectedItem as dynamic;
            var bookId = selectedBook.Id;

            // 创建请求对象
            var request = new AddOrUpdateRequest
            {
                Word = new VocabularyDto
                {
                    Word = txtWord.Text.Trim(),
                    Phonetic = txtPhonetic.Text.Trim()
                },
                Meaning = new VocabularyMeaningDto
                {
                    BookId = bookId,
                    PartOfSpeech = txtPartOfSpeech.Text.Trim(),
                    Meaning = txtMeaning.Text.Trim(),
                    Example = txtExample.Text.Trim()
                }
            };

            ShowStatus("正在添加/修改单词...");

            // 调用gRPC服务
            var result = await _vocabularyClient.AddOrUpdateAsync(request);

            // 显示结果
            rtbResult.Clear();
            if (result.Success)
            {
                rtbResult.SelectionColor = Color.Green;
                rtbResult.AppendText($"操作成功！\n\n");
                rtbResult.SelectionColor = Color.Black;
                rtbResult.AppendText($"单词: {txtWord.Text.Trim()}\n");
                if (!string.IsNullOrWhiteSpace(txtPhonetic.Text))
                {
                    rtbResult.AppendText($"音标: {txtPhonetic.Text.Trim()}\n");
                }
                rtbResult.AppendText($"词性: {txtPartOfSpeech.Text.Trim()}\n");
                rtbResult.AppendText($"词义: {txtMeaning.Text.Trim()}\n");
                if (!string.IsNullOrWhiteSpace(txtExample.Text))
                {
                    rtbResult.AppendText($"例句: {txtExample.Text.Trim()}\n");
                }
            }
            else
            {
                rtbResult.SelectionColor = Color.Red;
                rtbResult.AppendText($"操作失败！\n");
                rtbResult.SelectionColor = Color.Black;
                rtbResult.AppendText($"服务返回失败状态");
            }

            if (result.Success)
            {
                ShowStatus("单词添加/修改成功");
            }
            else
            {
                ShowStatus("单词添加/修改失败: 服务返回失败状态");
            }

            // 切换到结果标签页
            tabControl1.SelectedTab = tabPageResult;

        }
        catch (Exception ex)
        {
            ShowStatus($"操作失败: {ex.Message}");
            rtbResult.Clear();
            rtbResult.SelectionColor = Color.Red;
            rtbResult.AppendText($"操作失败: {ex.Message}\n\n");
            rtbResult.AppendText($"堆栈跟踪: {ex.StackTrace}");
            tabControl1.SelectedTab = tabPageResult;
        }
    }

    #endregion
}