using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TaskItemForm : ImageFormBase
{
    private int _subject;
    private StuInfoDto _student;
    private string _role;
    private TaskItemDto _taskItem;

    public TaskItemForm()
    {
        InitializeComponent();
    }

    public string ButtonFunctionText
    {
        get => this.btn_Function.Text;
        set => this.btn_Function.Text = value;
    }

    public string ButtonSourceText
    {
        get => this.btn_Source.Text;
        set => btn_Source.Text = value;
    }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    protected override void SetMinSize()
    {
        base.SetMinSize();
        MinimumSize = new System.Drawing.Size(275, 200);
    }

    private void btn_Function_Click(object sender, EventArgs e)
    {
        if(Roles.IsTeacher(_role))
        {
            TaskIsWrong();
        }
        else if(Roles.IsParent(_role))
        {
            OpenImageFileDialog();
        }
    }

    private void btn_Source_Click(object sender, EventArgs e)
    {
        using var form = new ShowImageForm();
        form.ShowQuestion(_subject, _student.Grade, _taskItem.LibraryId);
        form.ShowDialogImage();
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if (Roles.IsTeacher(_role))
        {
            TaskIsPass();
        }
        else if (Roles.IsParent(_role))
        {
            CommitTask();
        }
    }

    private void TaskIsWrong()
    {
        if (string.IsNullOrEmpty(_taskItem.ResultImg) && string.IsNullOrEmpty(_taskItem.ResultTxt))
        {
            MessageBox.Show(@"还未作答");
            return;
        }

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

        DialogResult = DialogResult.OK;
        Close();
    }

    private void TaskIsPass()
    {
        if (string.IsNullOrEmpty(_taskItem.ResultImg) && string.IsNullOrEmpty(_taskItem.ResultTxt))
        {
            MessageBox.Show(@"还未作答");
            return;
        }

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

        DialogResult = DialogResult.OK;
        Close();
    }

    private void CommitTask()
    {
        if (_taskItem.IsCorrect && _taskItem.GradingDate != DateTime.MinValue)
        {
            MessageBox.Show(@"已完成，请勿重复提交");
            return;
        }

        if (ImageBytes == null || ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择答题结果图片上传");
            return;
        }

        var dto = new TaskCommitDto
        {
            TaskId = _taskItem.TaskId,
            ItemId = _taskItem.ItemId,
            ResultImg = this.ImageBase64
        };
        DataSourceItemObj = dto;

        DialogResult = DialogResult.OK;
        Close();
    }

    #region Public method

    public void SetTitle(int subject, StuInfoDto stu, TaskItemDto taskItem)
    {
        this.Text = $@"{stu.Name} - {SubjectApi.GetSubjectName(subject)} - {taskItem.ItemId}";
    }

    public void ShowTaskItem(int subject, StuInfoDto student, string role, TaskItemDto taskItem)
    {
        _subject = subject;
        _student = student;
        _role = role;
        _taskItem = taskItem;

        SetTitle(subject, student, taskItem);

        if (string.IsNullOrEmpty(taskItem.Feedback))
        {
            this.pal_Comments.Visible = false;
            this.pal_Comments.Height = 0;
        }
        else
        {
            this.textBox.Text = taskItem.Feedback;
        }

        if(Roles.IsParent(_role))
        {
            ShowImageByBase64String(taskItem.ResultImg);
        }
        else if (Roles.IsTeacher(_role))
        {
            if(!string.IsNullOrEmpty(taskItem.ResultImg))
            {
                ShowImageByBase64String(taskItem.ResultImg);
            }
            else
            {
                this.pal_Bottom.Visible = false;
                try
                {
                    var question = LibraryApi.Get(_student.Grade, _subject, _taskItem.LibraryId);
                    ShowImageByBase64String(question.Picture);
                }
                catch
                {
                    MessageBox.Show("获取题库信息失败");
                    DialogResult = DialogResult.Cancel;
                    this.Close();
                }
            }
        }
    }

    #endregion
}