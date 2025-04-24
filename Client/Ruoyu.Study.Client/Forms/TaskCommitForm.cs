using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Base;
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TaskCommitForm : ImageFormBase
{
    private int _subject;
    private StuInfoDto _student;
    private TaskItemDto _taskItem;

    private string _updatedFilePath;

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

    public TaskCommitDto Data { get; private set; }

    protected override void SetFormMinMaxSize()
    {
        base.SetFormMinMaxSize();
        MinimumSize = new System.Drawing.Size(275, 210);
    }

    public DialogResult ShowTaskItem(int subject, StuInfoDto student, TaskItemDto taskItem, IWin32Window owner = null)
    {
        _subject = subject;
        _student = student;
        _taskItem = taskItem;
        this.Text = $@"{_student.Name} {_taskItem.TaskId}-{_taskItem.ItemId}";

        if (string.IsNullOrEmpty(taskItem.Feedback))
        {
            this.pal_Comments.Visible = false;
            this.pal_Comments.Height = 0;
        }
        else
        {
            this.textBox.Text = taskItem.Feedback;
        }

        if (!string.IsNullOrEmpty(taskItem.ResultImg))
        {
            this.ShowImageByBase64String(taskItem.ResultImg);
        }

        return this.ShowDialog(owner);
    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog();
        dlg.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (dlg.ShowDialog() != DialogResult.OK
            || string.IsNullOrEmpty(dlg.FileName)
            || !File.Exists(dlg.FileName))
        {
            return;
        }

        _updatedFilePath = dlg.FileName;
        ShowImageByPath(_updatedFilePath);
    }

    private void btn_Source_Click(object sender, EventArgs e)
    {
        using var form = new QuestionForm();
        form.ShowQuestion(_student.Grade, _subject, _taskItem.LibraryId);
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if (_taskItem.IsCorrect && _taskItem.GradingDate != DateTime.MinValue)
        {
            MessageBox.Show(@"已完成，请勿重复提交");
            return;
        }

        if (string.IsNullOrEmpty(_updatedFilePath) ||this.ImageBytes == null || this.ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择答题结果图片上传");
            return;
        }

        Data = new TaskCommitDto
        {
            TaskId = _taskItem.TaskId,
            ItemId = _taskItem.ItemId,
            ResultImg = Convert.ToBase64String(this.ImageBytes.ToArray())
        };
        this.DialogResult = DialogResult.OK;
        this.Close();
    }
}