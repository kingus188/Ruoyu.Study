using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Library.Contract.Protos;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ruoyu.Study.Library.TestClient;

public partial class LibraryTestClientForm : Form
{
    private readonly LibraryGrpcService.LibraryGrpcServiceClient _client;
    private readonly ILogger<LibraryTestClientForm> _logger;

    public LibraryTestClientForm(ILogger<LibraryTestClientForm> logger)
    {
        _logger = logger;
        
        // 从工厂获取 gRPC 客户端
        var factory = Program.ServiceProvider?.GetService<IGrpcClientFactory>();
        if (factory == null)
            throw new InvalidOperationException("IGrpcClientFactory service not found");
        _client = factory.Get<LibraryGrpcService.LibraryGrpcServiceClient>("library");
        
        InitializeComponent();
        InitializeStatus();
    }

    private void InitializeStatus()
    {
        try
        {
            // 更新状态
            lblStatus.Text = "gRPC客户端已连接";
            lblStatus.ForeColor = System.Drawing.Color.Green;
            _logger.LogInformation("gRPC客户端初始化成功");
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"连接失败: {ex.Message}";
            lblStatus.ForeColor = System.Drawing.Color.Red;
            _logger.LogError(ex, "gRPC客户端初始化失败");
        }
    }

    #region 题目管理测试

    private async void btnAddQuestion_Click(object sender, EventArgs e)
    {
        try
        {
            var request = new AddOrUpdateQuestionRequest
            {
                Question = new QuestionDto
                {
                    Level = (int)numQuestionLevel.Value,
                    Type = int.Parse(cmbQuestionType.SelectedItem?.ToString() ?? "1"),
                    Content = txtQuestionContent.Text ?? "",
                    Subject = int.Parse(cmbSubject.SelectedItem?.ToString() ?? "1"),
                    Grade = int.Parse(cmbGrade.SelectedItem?.ToString() ?? "1")
                },
                Subject = int.Parse(cmbSubject.SelectedItem?.ToString() ?? "1"),
                Grade = int.Parse(cmbGrade.SelectedItem?.ToString() ?? "1"),
                UserId = txtUserId.Text
            };

            _logger.LogInformation("发送添加题目请求: 用户ID={UserId}, 学科={Subject}, 年级={Grade}", 
                request.UserId, request.Subject, request.Grade);
            
            var response = await _client.AddOrUpdateQuestionAsync(request);
            
            if (response.Success)
            {
                _logger.LogInformation("题目添加成功");
                MessageBox.Show("题目添加成功！", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                _logger.LogWarning("题目添加失败: {ErrorMessage}", response.ErrorMessage);
                MessageBox.Show($"添加失败: {response.ErrorMessage}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "添加题目时发生错误");
            MessageBox.Show($"添加题目时发生错误: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void btnGetQuestion_Click(object sender, EventArgs e)
    {
        try
        {
            var request = new GetQuestionRequest
            {
                QuestionId = txtQuestionId.Text ?? "",
                Subject = int.Parse(cmbSubject.SelectedItem?.ToString() ?? "1"),
                Grade = int.Parse(cmbGrade.SelectedItem?.ToString() ?? "1")
            };

            var response = await _client.GetQuestionAsync(request);
            
            // 显示题目信息
            txtQuestionContent.Text = response.Content;
            numQuestionLevel.Value = response.Level;
            cmbQuestionType.SelectedItem = response.Type.ToString();
            
            MessageBox.Show("题目获取成功！", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"获取题目时发生错误: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void btnSearchQuestions_Click(object sender, EventArgs e)
    {
        try
        {
            var request = new SearchQuestionsRequest
            {
                Keyword = txtSearchKeyword.Text ?? "",
                Level = (int)numQuestionLevel.Value,
                Type = int.Parse(cmbQuestionType.SelectedItem?.ToString() ?? "1"),
                Subject = int.Parse(cmbSubject.SelectedItem?.ToString() ?? "1"),
                Grade = int.Parse(cmbGrade.SelectedItem?.ToString() ?? "1"),
                Page = (int)numPage.Value,
                Size = (int)numSize.Value
            };

            var response = await _client.SearchQuestionsAsync(request);
            
            // 显示搜索结果
            lstQuestions.Items.Clear();
            foreach (var question in response.Items)
            {
                lstQuestions.Items.Add($"ID: {question.Id}, 内容: {question.Content.Substring(0, Math.Min(50, question.Content.Length))}...");
            }
            
            lblTotalCount.Text = $"总数: {response.TotalCount}";
            lblTotalPages.Text = $"总页数: {response.TotalPage}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"搜索题目时发生错误: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    #endregion

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (components != null)
            {
                components.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
