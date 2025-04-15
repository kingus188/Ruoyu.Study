using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;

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

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
        _stuInfo = stuInfo;
        _subject = subject;

        this.dgv_TaskInfo.DataSource = null;
        this.dgv_TaskItem.DataSource = null;
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        this.dgv_TaskInfo.DataSource = null;
        var tasks = WebApiClient.Instance.TaskUnfinished(_stuInfo.Id);
        this.dgv_TaskInfo.DataSource = tasks;
        this.dgv_TaskItem.DataSource = null;
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dgv_TaskInfo.SelectedRows.Count <= 0)
        {
            return;
        }

        if (this.dgv_TaskInfo.SelectedRows[0].DataBoundItem is not TaskInfoDto selected)
        {
            return;
        }

        var item = WebApiClient.Instance.TaskDetails(selected.TaskId, _stuInfo.Id);
        this.dgv_TaskItem.DataSource = null;
        this.dgv_TaskItem.DataSource = item;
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

        if (string.IsNullOrEmpty(selected.ResultImg) && string.IsNullOrEmpty(selected.ResultTxt))
        {
            MessageBox.Show("还未作答");
            return;
        }
    }
}