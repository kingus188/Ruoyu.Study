using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms.Question;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Ruoyu.Study.Client.Forms;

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
        SearchKnowledgeAndQuery();
    }

    /// <summary>
    /// 知识点搜索文本框回车事件
    /// </summary>
    private void txtKnowledgeSearch_KeyPress(object sender, KeyPressEventArgs e)
    {
        if (e.KeyChar == (char)Keys.Enter)
        {
            e.Handled = true;
            SearchKnowledgeAndQuery();
        }
    }

    /// <summary>
    /// 搜索知识点并查询题目
    /// </summary>
    private void SearchKnowledgeAndQuery()
    {
        var searchText = txtKnowledgeSearch.Text.Trim();
        if (string.IsNullOrEmpty(searchText))
        {
            MessageBox.Show("请输入知识点搜索关键词", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtKnowledgeSearch.Focus();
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

            // 过滤当前年级和学科的知识点
            var filteredKnowledge = knowledgeList.Where(k => k.Grade == _stuInfo.Grade && k.Subject == _subject).ToList();
            if (filteredKnowledge.Count == 0)
            {
                MessageBox.Show("未找到匹配当前年级和学科的知识点", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 如果只有一个知识点，直接查询
            if (filteredKnowledge.Count == 1)
            {
                _currentKnowledgeId = filteredKnowledge[0].Id;
                QueryByKnowledge();
            }
            else
            {
                // 使用简化的选择方式 - 直接显示第一个匹配项
                var selectedKnowledge = filteredKnowledge.FirstOrDefault();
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
            // 添加调试信息
            MessageBox.Show($"准备打开标签管理界面\n题目ID: {selectedQuestion.Id}\n年级: {_stuInfo.Grade}\n学科: {_subject}", "调试信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
            
            using var form = new QuestionTagForm(selectedQuestion, _stuInfo.Grade, _subject);
            if (form.ShowDialog() == DialogResult.OK)
            {
                MessageBox.Show("知识点标签更新成功", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                // 刷新当前页面
                Query();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"管理知识点标签时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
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