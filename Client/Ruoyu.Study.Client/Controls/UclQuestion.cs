using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms;
using System;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclQuestion : UserControl, IBusinessControl
{
    private StuInfoDto _stuInfo;
    private int _subject;

    private const int PageSize = 20;
    private PageResultDto<QuestionDto> _currentData;

    public UclQuestion()
    {
        InitializeComponent();
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _stuInfo = stuInfo;
        _subject = subject;

        ShowQuestions(null);
    }

    private void btn_Query_Click(object sender, System.EventArgs e)
    {
        Query();
    }

    private void btn_New_Click(object sender, System.EventArgs e)
    {
        using var form = new QuestionUploadForm();
        if (form.OpenFileShowDialog(_subject, _stuInfo.Grade) != DialogResult.OK) return;

        var questionDto = LibraryApi.Commit(_stuInfo.Grade, _subject, new AddQuestionDto
        {
            Picture = Convert.ToBase64String(form.ImageBytes.ToArray())
        });
        if (questionDto == null)
        {
            MessageBox.Show(@"上传失败");
        }
        else
        {
            Query();
        }
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0
            || this.dataGridView.SelectedRows[0].DataBoundItem is not QuestionDto selected)
        {
            return;
        }

        using var form = new QuestionShowForm();
        form.ShowQuestion(_stuInfo.Grade, _subject, selected.Id);
    }

    private void btn_Pre_Click(object sender, System.EventArgs e)
    {
        if (_currentData == null) return;
        if (_currentData.PageNumber <= 1) return;
        var request = new QueryQuestionDto
        {
            PageNumber = _currentData.PageNumber - 1,
            PageSize = PageSize
        };
        Query(request);
    }

    private void btn_Next_Click(object sender, System.EventArgs e)
    {
        if (_currentData == null) return;
        if (_currentData.PageNumber == _currentData.TotalPage) return;
        var request = new QueryQuestionDto
        {
            PageNumber = _currentData.PageNumber + 1,
            PageSize = PageSize
        };
        Query(request);
    }

    private void Query(QueryQuestionDto request = null)
    {
        if(request == null)
        {
            request = new QueryQuestionDto { PageSize = PageSize };
        }

        var response = LibraryApi.Query(_stuInfo.Grade, _subject, request);
        if (response?.Items == null || response.Items.Count < 1)
        {
            MessageBox.Show(@"无任何数据");
            return;
        }

        _currentData = response;
        ShowQuestions(_currentData);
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
}