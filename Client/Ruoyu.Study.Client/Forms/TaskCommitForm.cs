using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Base;
using System;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TaskCommitForm : ImageFormBase
{
    private int _subject;
    private StuInfoDto _student;
    private TaskItemDto _taskItem;

    public TaskCommitForm()
    {
        InitializeComponent();
        this.StartPosition = FormStartPosition.CenterParent;
    }

    public string ButtonSelectText
    {
        get => this.btn_Select.Text;
        set => this.btn_Select.Text = value;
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

    protected override void SetMinMaxSize()
    {
        base.SetMinMaxSize();
        MinimumSize = new System.Drawing.Size(275, 210);
    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        OpenImageFileDialog();
    }

    private void btn_Source_Click(object sender, EventArgs e)
    {
        using var form = new ShowImageForm();
        form.ShowQuestion(_subject, _student.Grade, _taskItem.LibraryId);
        form.ShowDialogImage();
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if (_taskItem.IsCorrect && _taskItem.GradingDate != DateTime.MinValue)
        {
            MessageBox.Show(@"已完成，请勿重复提交");
            return;
        }

        if (this.ImageBytes == null || this.ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择答题结果图片上传");
            return;
        }

        DataSourceItemObj = new TaskCommitDto
        {
            TaskId = _taskItem.TaskId,
            ItemId = _taskItem.ItemId,
            ResultImg = Convert.ToBase64String(this.ImageBytes.ToArray())
        };
        this.DialogResult = DialogResult.OK;
        this.Close();
    }

    public DialogResult ShowTaskItem(int subject, StuInfoDto student, TaskItemDto taskItem, IWin32Window owner = null)
    {
        _subject = subject;
        _student = student;
        _taskItem = taskItem;

        this.Text = $@"{_student.Name} {_taskItem.TaskId}-{_taskItem.ItemId}";

        ShowFeedback(taskItem);

        if (!string.IsNullOrEmpty(taskItem.ResultImg))
        {
            this.ShowImageByBase64String(taskItem.ResultImg);
        }

        return this.ShowDialog(owner);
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
}