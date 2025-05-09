using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclQuestion : UserControl, IBusinessControl
{
    private LoginStatus _loginStatus;
    private StuInfoDto _stuInfo;
    private int _subject;

    private const int PageSize = 20;
    private PageResultDto<QuestionDto> _currentPageData;

    private readonly Dictionary<string, QuestionDto> _selected = [];

    public UclQuestion()
    {
        InitializeComponent();
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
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
        using var form = new ShowImageForm();
        form.Text = $@"{SubjectApi.GetSubjectName(_subject)} - {GradeApi.GetGradeName(_stuInfo.Grade)}";
        form.OpenImageFileDialog();
        if (form.ShowDialogImage() != DialogResult.OK) return;

        var dto = new AddQuestionDto
        {
            Picture = form.ImageBase64
        };
        var result = LibraryApi.Commit(_stuInfo.Grade, _subject, dto);
        if (result == null)
        {
            MessageBox.Show(@"上传失败");
        }
        else
        {
            Query();
        }
    }

    private void btn_Function_Click(object sender, EventArgs e)
    {
        if (_selected.Count <= 0) return;
        if (!_loginStatus.IsTeacher()) return;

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
}