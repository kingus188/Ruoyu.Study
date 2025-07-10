using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TaskDetailsForm : Form
{
    private int _subject;
    private StuInfoDto _stuInfo;
    private Dictionary<string, MistakeDto> _mistakes;
    private Dictionary<string, QuestionDto> _questions;

    public TaskDetailsForm()
    {
        InitializeComponent();
    }

    public void Init(Dictionary<string, MistakeDto> mistakes, StuInfoDto stuInfo, int subject)
    {
        Init(stuInfo, subject);
        _mistakes = mistakes;
        ShowData(_mistakes);
    }

    public void Init(Dictionary<string, QuestionDto> questions, StuInfoDto stuInfo, int subject)
    {
        Init(stuInfo, subject);
        _questions = questions;
        ShowData(_questions);
    }

    private void Init(StuInfoDto stuInfo, int subject)
    {
        _subject = subject;
        _stuInfo = stuInfo;
    }

    private void ShowData<T>(Dictionary<string, T> data)
    {
        this.dataGridView.DataSource = null;
        if (data != null)
        {
            this.dataGridView.DataSource = data.Values.ToList();
        }
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if(this.dataGridView.SelectedRows.Count <= 0) return;

        if (this.dataGridView.SelectedRows[0].DataBoundItem is MistakeDto mistake)
        {
            var mistakeDetail = MistakeApi.Detail(mistake.Id, _stuInfo.Id, true);

            using var form = new ShowImageForm();
            form.ButtonOkText = @"删除";
            form.ShowMistake(_stuInfo, mistakeDetail);
            if (form.ShowDialogImage(this) != DialogResult.OK) return;

            _mistakes?.Remove(form.GetDataSourceItem<MistakeDto>().Id);
            ShowData(_mistakes);
        }

        if (this.dataGridView.SelectedRows[0].DataBoundItem is QuestionDto question)
        {
            using var form = new ShowImageForm();
            form.ButtonOkText = @"删除";
            form.ShowQuestion(_subject, _stuInfo.Grade, question.Id);
            if (form.ShowDialogImage(this) != DialogResult.OK) return;

            _questions?.Remove(form.GetDataSourceItem<QuestionDto>().Id);
            ShowData(_questions);
        }
    }

    private void btn_Commit_Click(object sender, EventArgs e)
    {
        var taskId = string.Empty;
        var questionIdList = new List<string>();
        if (_mistakes is { Count: > 0 })
        {
            questionIdList = _mistakes.Values.Select(x => x.LibraryId).ToList();
        }

        if(_questions is { Count: > 0 })
        {
            questionIdList = _questions.Values.Select(x => x.Id).ToList();
        }

        if(questionIdList is { Count: > 0 })
        {
            taskId = TaskApi.New(_stuInfo.Id, new NewTaskDto
            {
                Questions = questionIdList,
                Subject = _subject
            });
        }

        if (string.IsNullOrEmpty(taskId)) return;

        _mistakes?.Clear();
        _questions?.Clear();
        DialogResult = DialogResult.OK;
        Close();
    }
}