using Microsoft.Extensions.Logging;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ruoyu.Study.Grpc.Vocabulary.Test
{
    public partial class MainForm : Form
    {
        private readonly VocabularyGrpcService.VocabularyGrpcServiceClient _vocabularyClient;
        private readonly VocabularyBookGrpcService.VocabularyBookGrpcServiceClient _vocabularyBookClient;
        private readonly ILogger<MainForm> _logger;

        public MainForm(
            VocabularyGrpcService.VocabularyGrpcServiceClient vocabularyClient,
            VocabularyBookGrpcService.VocabularyBookGrpcServiceClient vocabularyBookClient,
            ILogger<MainForm> logger)
        {
            InitializeComponent();
            _vocabularyClient = vocabularyClient;
            _vocabularyBookClient = vocabularyBookClient;
            _logger = logger;
            
            txtStatus.Text = "客户端初始化成功";
            _logger.LogInformation("gRPC clients initialized successfully");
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

    #endregion
    }
}