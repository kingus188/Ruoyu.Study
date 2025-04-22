using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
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
        this.dgv_TaskInfo.DataSource = TaskApi.Unfinished(_stuInfo.Id);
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

        // temp
        var images = TaskApi.Print(_stuInfo.Id, selected.TaskId);
        var print = new PrintHelper();
        print.Print(images);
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

        TaskApi.Grading(_stuInfo.Id, form.Data);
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

        var message = TaskApi.Commit(_stuInfo.Id, form.Data);
        if (!string.IsNullOrEmpty(message) && message != "true")
        {
            MessageBox.Show(message);
        }
        RefreshTaskDetail();
    }

    private void RefreshTaskDetail()
    {
        var item = TaskApi.Details(_stuInfo.Id, CurrentTask.TaskId);
        this.dgv_TaskItem.DataSource = null;
        this.dgv_TaskItem.DataSource = item;
    }
}