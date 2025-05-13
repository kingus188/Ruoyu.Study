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

    private void btn_PrintSource_Click(object sender, EventArgs e)
    {
        if (CurrentTask == null) return;
        var images = TaskApi.PrintMistake(_stuInfo.Id, CurrentTask.TaskId);

        if (images == null || images.Count == 0)
        {
            MessageBox.Show(@"无数据");
            return;
        }
        var print = new PrintApi();
        print.Print(images);
        MessageBox.Show(@"打印完成");
    }

    private void btn_PrintQuestion_Click(object sender, EventArgs e)
    {
        if (CurrentTask == null) return;
        var images = TaskApi.Print(_stuInfo.Id, CurrentTask.TaskId);

        if (images == null || images.Count == 0)
        {
            MessageBox.Show(@"无数据");
            return;
        }
        var print = new PrintApi();
        print.Print(images);
        MessageBox.Show(@"打印完成");
    }

    private void TeacherTaskItem(TaskItemDto taskItem)
    {
        using var form = new TaskItemForm();
        form.ButtonFunctionText = @"错误";
        form.ButtonSourceText = @"原题";
        form.ButtonOkText = @"正确";
        form.ShowTaskItem(_subject, _stuInfo, _loginStatus, taskItem);
        if (form.ShowDialog() != DialogResult.OK) return;

        TaskTeacherApi.Grading(_stuInfo.Id, form.GetDataSourceItem<TaskGradingDto>());
        RefreshTaskDetail();
    }

    private void ParentsTaskItem(TaskItemDto taskItem)
    {
        using var form = new TaskItemForm();
        form.ButtonFunctionText = @"上传";
        form.ButtonSourceText = @"原题";
        form.ButtonOkText = @"提交";
        form.ShowTaskItem(_subject, _stuInfo, _loginStatus, taskItem);
        if (form.ShowDialog() != DialogResult.OK) return;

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