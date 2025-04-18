using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclTask : UserControl, IBusinessControl
{
    private LoginStatus _loginStatus;
    private StuInfoDto _stuInfo;

    public UclTask()
    {
        InitializeComponent();
        this.splitContainer.SplitterDistance = this.splitContainer.Height / 2;
    }

    public TaskInfoDto CurrentTask { get; private set; }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
        _stuInfo = stuInfo;
        ClearAll();
    }

    private void ClearAll()
    {
        CurrentTask = null;
        this.dgv_TaskInfo.DataSource = null;
        this.dgv_TaskItem.DataSource = null;
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        ClearAll();
        this.dgv_TaskInfo.DataSource = WebApiClient.Instance.TaskUnfinished(_stuInfo.Id);
    }

    private void dgv_TaskInfo_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dgv_TaskInfo.SelectedRows.Count <= 0)
        {
            return;
        }
        if (this.dgv_TaskInfo.SelectedRows[0].DataBoundItem is not TaskInfoDto selected)
        {
            return;
        }

        CurrentTask = selected;
        RefreshTaskDetail();
    }

    private void dgv_TaskItem_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dgv_TaskItem.SelectedRows.Count <= 0)
        {
            return;
        }
        if (this.dgv_TaskItem.SelectedRows[0].DataBoundItem is not TaskItemDto selected)
        {
            return;
        }

        switch (_loginStatus.Role)
        {
            case Roles.Teacher:
                TeacherTaskItem(selected);
                break;
            case Roles.Parents:
                ParentsTaskItem(selected);
                break;
            default:
                MessageBox.Show(@"无权限");
                break;
        }
    }

    private void btn_ShowComments_Click(object sender, EventArgs e)
    {
        if (this.dgv_TaskItem.SelectedRows.Count <= 0)
        {
            return;
        }
        if (this.dgv_TaskItem.SelectedRows[0].DataBoundItem is not TaskItemDto selected)
        {
            return;
        }
        if (string.IsNullOrEmpty(selected.Feedback))
        {
            return;
        }
        var form = new CommentsForm();
        form.HideAllButton();
        form.Value = selected.Feedback;
        form.ShowDialog(this);
    }

    private void TeacherTaskItem(TaskItemDto taskItem)
    {
        if (string.IsNullOrEmpty(taskItem.ResultImg) && string.IsNullOrEmpty(taskItem.ResultTxt))
        {
            MessageBox.Show(@"还未作答");
            return;
        }

        using var form = new ImageForm();
        form.ButtonSelectVisible = false;
        form.ButtonSourceText = @"原题";
        form.ButtonWrongText = @"错误";
        form.ButtonOkText = @"正确";
        form.Text = $@"{_stuInfo.Name} {taskItem.TaskId}-{taskItem.ItemId}";
        form.ShowImageByBase64String(taskItem.ResultImg);

        var dialogResult = form.ShowDialog();
        if (dialogResult != DialogResult.OK && dialogResult != DialogResult.Yes) return;

        var data = new TaskGradingDto
        {
            TaskId = taskItem.TaskId,
            ItemId = taskItem.ItemId
        };
        if (dialogResult == DialogResult.OK)
        {
            data.IsCorrect = true;
        }
        else
        {
            data.IsCorrect = false;
            data.Comments = form.Comments;
        }
        WebApiClient.Instance.TaskGrading(_stuInfo.Id, data);
        RefreshTaskDetail();
    }

    private void ParentsTaskItem(TaskItemDto taskItem)
    {
        if (taskItem.IsCorrect || taskItem.GradingDate != DateTime.MinValue)
        {
            MessageBox.Show(@"已完成");
            return;
        }

        using var form = new ImageForm();
        form.ButtonWrongVisible = false;
        form.ButtonSelectText = @"选择";
        form.ButtonSourceText = @"原题";
        form.Text = $@"{_stuInfo.Name} {taskItem.TaskId}-{taskItem.ItemId}";
        if (form.ShowDialog() != DialogResult.OK) return;

        if (form.ImageBytes == null || form.ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择答题结果图片上传");
            return;
        }

        var errorMsg = WebApiClient.Instance.TaskCommit(_stuInfo.Id,
            new TaskCommitDto
            {
                TaskId = taskItem.TaskId,
                ItemId = taskItem.ItemId,
                ResultImg = Convert.ToBase64String(form.ImageBytes.ToArray())
            });
        if (!string.IsNullOrEmpty(errorMsg) && errorMsg != "true")
        {
            MessageBox.Show(errorMsg);
        }
        RefreshTaskDetail();
    }

    private void RefreshTaskDetail()
    {
        var item = WebApiClient.Instance.TaskDetails(_stuInfo.Id, CurrentTask.TaskId);
        this.dgv_TaskItem.DataSource = null;
        this.dgv_TaskItem.DataSource = item;
    }
}