using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclTask : UserControl, IBusinessControl
{
    private LoginStatus _loginStatus;
    private StuInfoDto _stuInfo;
    private int _subject;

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
        _subject = subject;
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
            case Roles.Assistant:
            case Roles.Consultant:
            case Roles.Administrator:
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

        using var form = new TeacherCheckForm();
        form.ButtonSourceText = @"题目";
        form.ButtonWrongText = @"错误";
        form.ButtonOkText = @"正确";
        var dialogResult = form.ShowTaskItem(_subject, _stuInfo, taskItem);
        if (dialogResult != DialogResult.OK) return;

        WebApiClient.Instance.TaskGrading(_stuInfo.Id, form.Data);
        RefreshTaskDetail();
    }

    private void ParentsTaskItem(TaskItemDto taskItem)
    {
        using var form = new TaskCommitForm();
        form.ButtonSelectText = @"选择";
        form.ButtonSourceText = @"题目";
        form.ButtonOkText = @"上传";
        var dialogResult = form.ShowTaskItem(_subject, _stuInfo, taskItem, this);
        if (dialogResult != DialogResult.OK) return;

        var message = WebApiClient.Instance.TaskCommit(_stuInfo.Id, form.Data);
        if (!string.IsNullOrEmpty(message) && message != "true")
        {
            MessageBox.Show(message);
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