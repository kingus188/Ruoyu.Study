using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclQuestion : UserControl, IBusinessControl
{
    private string _role;
    private StuInfoDto _stuInfo;
    private int _subject;

    private const int PageSize = 20;
    private PageResultDto<QuestionDto> _currentPageData;

    private readonly Dictionary<string, QuestionDto> _selected = [];
    private string _currentKnowledgeId = "";

    public UclQuestion()
    {
        InitializeComponent();
    }

    public void Init(string role, StuInfoDto stuInfo, int subject)
    {
        _role = role;
        _stuInfo = stuInfo;
        _subject = subject;

        btn_Function.Text = @"已选";
        ShowQuestions(null);
    }

    private void btn_Query_Click(object sender, EventArgs e)
    {
        Query();
    }

    private void btn_New_Click(object sender, EventArgs e)
    {
        using var form = new QuestionUploadForm();
        form.Text = $@"{SubjectApi.GetSubjectName(_subject)} - {GradeApi.GetGradeName(_stuInfo.Grade)}";
        if (form.ShowDialog() != DialogResult.OK) return;

        var dto = new AddQuestionDto
        {
            Picture = form.ImageBase64,
            Content = form.Content
        };
        var result = LibraryApi.Commit(_stuInfo.Grade, _subject, dto);
        if (result == null)
        {
            MessageBox.Show(@"上传失败");
        }
        else
        {
            MessageBox.Show(@"题目上传成功");
            Query();
        }
    }

    private void btn_Function_Click(object sender, EventArgs e)
    {
        if (_selected.Count <= 0) return;
        if (!Roles.IsTeacher(_role)) return;

        using var form = new TaskDetailsForm();
        form.Init(_selected, _stuInfo, _subject);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            MessageBox.Show(@"任务添加成功");
        }
        UpdateSelectedButtonText();
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0
            || this.dataGridView.SelectedRows[0].DataBoundItem is not QuestionDto selected)
        {
            return;
        }

        using var form = new ShowImageForm();
        form.ButtonOkText = @"加入作业";
        form.ShowQuestion(_subject, _stuInfo.Grade, selected.Id);
        if (form.ShowDialogImage() != DialogResult.OK) return;


        _selected.TryAdd(selected.Id, selected);
        UpdateSelectedButtonText();
    }

    private void btn_Pre_Click(object sender, EventArgs e)
    {
        if (_currentPageData == null) return;
        if (_currentPageData.PageNumber <= 1) return;
        var request = new QueryQuestionDto
        {
            PageNumber = _currentPageData.PageNumber - 1,
            PageSize = PageSize
        };
        Query(request);
    }

    private void btn_Next_Click(object sender, EventArgs e)
    {
        if (_currentPageData == null) return;
        if (_currentPageData.PageNumber == _currentPageData.TotalPage) return;
        var request = new QueryQuestionDto
        {
            PageNumber = _currentPageData.PageNumber + 1,
            PageSize = PageSize
        };
        Query(request);
    }

    private void Query(QueryQuestionDto request = null)
    {
        request ??= new QueryQuestionDto { PageSize = PageSize };

        var response = LibraryApi.Query(_stuInfo.Grade, _subject, request);
        if (response?.Items == null || response.Items.Count < 1)
        {
            MessageBox.Show(@"无任何数据");
            return;
        }

        _currentPageData = response;
        ShowQuestions(_currentPageData);
    }

    private void ShowQuestions(PageResultDto<QuestionDto> data)
    {
        if (data == null)
        {
            dataGridView.DataSource = null;
            pal_Page.Visible = false;
        }
        else
        {
            dataGridView.DataSource = data.Items;
            pal_Page.Visible = true;
            lbl_Total.Text = $@"总页:{data.TotalPage}";
            lbl_Current.Text = $@"当前:{data.PageNumber}";
        }
    }

    private void UpdateSelectedButtonText()
    {
        var count = _selected.Count > 0 ? $"({_selected.Count})" : string.Empty;
        btn_Function.Text = $@"已选{count}";
    }

    /// <summary>
    /// 按知识点查询按钮点击事件
    /// </summary>
    private void btnKnowledgeSearch_Click(object sender, EventArgs e)
    {
        var searchText = txtKnowledgeSearch.Text.Trim();
        if (string.IsNullOrEmpty(searchText))
        {
            MessageBox.Show("请输入知识点搜索关键词", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            // 搜索知识点
            var knowledgeList = Knowledge.Search(searchText);
            if (knowledgeList == null || knowledgeList.Count == 0)
            {
                MessageBox.Show("未找到匹配的知识点", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 如果只有一个知识点，直接查询
            if (knowledgeList.Count == 1)
            {
                _currentKnowledgeId = knowledgeList[0].Id;
                QueryByKnowledge();
            }
            else
            {
                // 使用简化的选择方式 - 直接显示第一个匹配项
                var selectedKnowledge = knowledgeList.FirstOrDefault();
                if (selectedKnowledge != null)
                {
                    _currentKnowledgeId = selectedKnowledge.Id;
                    QueryByKnowledge();
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"搜索知识点时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// 知识点标签管理按钮点击事件
    /// </summary>
    private void btnKnowledgeTags_Click(object sender, EventArgs e)
    {
        if (dataGridView.SelectedRows.Count <= 0)
        {
            MessageBox.Show("请先选择要管理标签的题目", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var selectedQuestion = dataGridView.SelectedRows[0].DataBoundItem as QuestionDto;
        if (selectedQuestion == null) return;

        try
        {
            // 简化标签管理 - 直接显示当前标签信息
            var currentTags = LibraryApi.GetTags(_stuInfo.Grade, _subject, selectedQuestion.Id);
            var tagNames = currentTags?.Select(t => t.Name).ToList() ?? new List<string>();
            
            var message = tagNames.Count > 0 
                ? $"当前题目的知识点标签：\n{string.Join("\n", tagNames)}"
                : "当前题目暂无知识点标签";
                
            MessageBox.Show(message, "知识点标签信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"获取知识点标签时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// 根据知识点ID查询题目
    /// </summary>
    private void QueryByKnowledge()
    {
        if (string.IsNullOrEmpty(_currentKnowledgeId))
        {
            Query(); // 回退到普通查询
            return;
        }

        try
        {
            var response = LibraryApi.GetQuestionsByKnowledge(_stuInfo.Grade, _subject, _currentKnowledgeId, 1, PageSize);
            if (response?.Items == null || response.Items.Count < 1)
            {
                MessageBox.Show("该知识点下暂无题目", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _currentPageData = response;
            ShowQuestions(_currentPageData);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"查询知识点相关题目时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}