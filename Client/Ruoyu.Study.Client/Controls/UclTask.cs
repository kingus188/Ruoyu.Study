using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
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

    public TaskInfoDto CurrentTask
    {
        get
        {
            if (this.dgv_TaskInfo.SelectedRows.Count <= 0)
            {
                return null;
            }
            return this.dgv_TaskInfo.SelectedRows[0].DataBoundItem is not TaskInfoDto selected ? null : selected;
        }
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
        _stuInfo = stuInfo;
        _subject = subject;
        ClearAll();

        btn_Print.Visible = _loginStatus.IsParent();
    }

    private void ClearAll()
    {
        this.dgv_TaskInfo.DataSource = null;
        this.dgv_TaskItem.DataSource = null;
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        ClearAll();
        this.dgv_TaskInfo.DataSource = TaskApi.Unfinished(_stuInfo.Id);
    }

    private void dgv_TaskInfo_CellClick(object sender, DataGridViewCellEventArgs e)
    {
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

        if (_loginStatus.IsTeacher())
        {
            TeacherTaskItem(selected);
        }
        else if (_loginStatus.IsParent())
        {
            ParentsTaskItem(selected);
        }
        else
        {
            MessageBox.Show(@"无权限");
        }
    }

    private void btn_Print_Click(object sender, EventArgs e)
    {
        if (CurrentTask == null) return;
        var images = TaskApi.Print(_stuInfo.Id, CurrentTask.TaskId);
        var print = new PrintApi();
        print.Print(images);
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
        form.ShowTaskItem(_subject, _stuInfo, taskItem);
        if (form.ShowDialog() != DialogResult.OK) return;

        TaskTeacherApi.Grading(_stuInfo.Id, form.GetDataSourceItem<TaskGradingDto>());
        RefreshTaskDetail();
    }

    private void ParentsTaskItem(TaskItemDto taskItem)
    {
        using var form = new TaskCommitForm();
        form.ButtonSelectText = @"选择";
        form.ButtonSourceText = @"题目";
        form.ButtonOkText = @"上传";
        form.SetTitle(_subject, _stuInfo, taskItem);
        form.ShowTaskItem(_subject, _stuInfo, taskItem);
        if (form.ShowDialog() != DialogResult.OK) return;

        var dto = new TaskCommitDto
        {
            TaskId = taskItem.TaskId,
            ItemId = taskItem.ItemId,
            ResultImg = form.ImageBase64
        };
        var message = TaskApi.Commit(_stuInfo.Id, form.GetDataSourceItem<TaskCommitDto>());
        if (!string.IsNullOrEmpty(message) && message != "true")
        {
            MessageBox.Show(message);
        }
        RefreshTaskDetail();
    }

    private void RefreshTaskDetail()
    {
        if (CurrentTask == null) return;
        var item = TaskApi.Details(_stuInfo.Id, CurrentTask.TaskId);
        this.dgv_TaskItem.DataSource = null;
        this.dgv_TaskItem.DataSource = item;
    }
}