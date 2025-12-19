using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Test.Controls;
using Ruoyu.Study.Vocabulary.Test.Forms;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

namespace Ruoyu.Study.Grpc.Vocabulary.Test
{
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
        }
        
        private void InitializeBookManagerLayout()
        {
            // 清除所有控件
            tabPage1.Controls.Clear();
            
            // 创建容器面板，为分页控件留出顶部空间
            Panel containerPanel = new Panel();
            containerPanel.Dock = DockStyle.Fill;
            containerPanel.Padding = new Padding(0, 10, 0, 0); // 顶部留出10像素空间
            
            // 添加BookManager控件到容器面板
            bookManager.Dock = DockStyle.Fill;
            containerPanel.Controls.Add(bookManager);
            
            // 将容器面板添加到tabPage1
            tabPage1.Controls.Add(containerPanel);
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
                // 如果结果控件尚未初始化，使用MessageBox作为备用
                MessageBox.Show(message, isError ? "错误" : "信息");
            }
        }

        #endregion
    }
}