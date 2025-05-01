using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Base;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TeacherCheckForm : ImageFormBase
{
    private int _subject;
    private StuInfoDto _student;
    private TaskItemDto _taskItem;

    public TeacherCheckForm()
    {
        InitializeComponent();
    }

    public string ButtonSourceText
    {
        get => this.btn_Source.Text;
        set => btn_Source.Text = value;
    }

    public string ButtonWrongText
    {
        get => this.btn_Wrong.Text;
        set => this.btn_Wrong.Text = value;
    }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    protected override void SetMinMaxSize()
    {
        base.SetMinMaxSize();
        MinimumSize = new System.Drawing.Size(275, 200);
    }

    private void btn_Source_Click(object sender, EventArgs e)
    {
        using var form = new ShowImageForm();
        form.ShowQuestion(_subject, _student.Grade, _taskItem.LibraryId);
        form.ShowDialogImage();
    }

    private void btn_Wrong_Click(object sender, EventArgs e)
    {
        using var form = new CommentsForm();
        form.Text = @"错误原因";
        form.DefaultValue = @"如果有必要，可以写下错误原因";
        form.ButtonOkText = @"提交";
        if (form.ShowDialog() != DialogResult.OK) return;

        var dto = new TaskGradingDto
        {
            TaskId = _taskItem.TaskId,
            ItemId = _taskItem.ItemId,
            IsCorrect = false
        };
        if (!string.IsNullOrEmpty(form.Value))
        {
            dto.Comments = form.Value;
        }
        DataSourceItemObj = dto;

        this.DialogResult = DialogResult.OK;
        this.Close();
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if (_taskItem.IsCorrect
            && _taskItem.GradingDate.HasValue
            && _taskItem.GradingDate > DateTime.MinValue)
        {
            MessageBox.Show(@"请勿重复提交");
            return;
        }

        DataSourceItemObj = new TaskGradingDto
        {
            TaskId = _taskItem.TaskId,
            ItemId = _taskItem.ItemId,
            IsCorrect = true
        };
        this.DialogResult = DialogResult.OK;
        this.Close();
    }

    private void ShowFeedback(TaskItemDto taskItem)
    {
        if (string.IsNullOrEmpty(taskItem.Feedback))
        {
            this.pal_Comments.Visible = false;
            this.pal_Comments.Height = 0;
        }
        else
        {
            this.textBox.Text = taskItem.Feedback;
        }
    }

    public void ShowTaskItem(int subject, StuInfoDto student, TaskItemDto taskItem)
    {
        _subject = subject;
        _student = student;
        _taskItem = taskItem;

        this.Text = $@"{_student.Name} {_taskItem.TaskId}-{_taskItem.ItemId}";

        ShowFeedback(taskItem);
        ShowImageByBase64String(taskItem.ResultImg);
    }
}