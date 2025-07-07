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

    public TaskInfoDto SelectedTask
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

        if(_loginStatus.IsTeacher() == false)
        {
            btn_Delete.Visible = false;
        }
    }

    private void ClearAll()
    {
        this.dgv_TaskInfo.DataSource = null;
        this.dgv_TaskItem.DataSource = null;
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        RefreshTaskList();
    }

    private void btn_Delete_Click(object sender, EventArgs e)
    {
        if (!_loginStatus.IsTeacher()) { return; }

        if (SelectedTask == null) return;


        if(MessageBox.Show(@"确定要删除此任务整个数据吗？", @"确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            != DialogResult.Yes)
        {
            return;
        }

        var ret = TaskTeacherApi.Delete(_stuInfo.Id, SelectedTask.TaskId);
        if(ret)
        {
            RefreshTaskList();
        }
        else
        {
            MessageBox.Show(@"删除失败");
        }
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
        if (SelectedTask == null) return;
        var images = TaskApi.PrintMistake(_stuInfo.Id, SelectedTask.TaskId);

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
        if (SelectedTask == null) return;
        var images = TaskApi.Print(_stuInfo.Id, SelectedTask.TaskId);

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

    private void RefreshTaskList()
    {
        ClearAll();
        this.dgv_TaskInfo.DataSource = TaskApi.Unfinished(_stuInfo.Id);
    }

    private void RefreshTaskDetail()
    {
        if (SelectedTask == null) return;
        var item = TaskApi.Detail(_stuInfo.Id, SelectedTask.TaskId);
        this.dgv_TaskItem.DataSource = null;
        this.dgv_TaskItem.DataSource = item;
    }
}