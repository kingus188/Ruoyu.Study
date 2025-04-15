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
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
        _stuInfo = stuInfo;
        _subject = subject;

        this.dataGridView.DataSource = null;
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        this.dataGridView.DataSource = null;
        var tasks = WebApiClient.Instance.TaskUnfinished(_stuInfo.Id);
        this.dataGridView.DataSource = tasks;
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0)
        {
            return;
        }

        if (this.dataGridView.SelectedRows[0].DataBoundItem is not TaskInfoDto selected)
        {
            return;
        }

        var item = WebApiClient.Instance.TaskDetails(selected.TaskId, _stuInfo.Id);
    }
}