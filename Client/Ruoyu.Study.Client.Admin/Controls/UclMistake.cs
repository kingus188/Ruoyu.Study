using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using Ruoyu.Client.Manage.Api;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;

namespace Ruoyu.Study.Client.Admin.Controls;

public partial class UclMistake : UserControl
{
    public UclMistake()
    {
        InitializeComponent();
        this.uclStuList1.GetStudents = () => WebApiClient.Instance.GetAllStudent().Items;
    }

    private void btn_Add_Click(object sender, EventArgs e)
    {
        using var form = new MistakeForm();
        var stuId = this.uclStuList1.SelectedStudent.Id;
        form.Init(stuId);
        form.ShowDialog();
    }

    private void btn_Next_Click(object sender, EventArgs e)
    {
        var stuId = this.uclStuList1.SelectedStudent.Id;
        var data = WebApiClient.Instance.QueryMistake(stuId, new QueryMistakeDto
        {
            SubjectId = 1,
            Before = DateTime.Now
        });
        this.dgv_Mistake.DataSource = null;
        this.dgv_Mistake.DataSource = data;
    }

    private void btn_Show_Click(object sender, EventArgs e)
    {
        if(dgv_Mistake.CurrentRow is { DataBoundItem: MistakeDto mistake })
        {
            using var form = new MistakeForm();
            form.Init(mistake);
            form.ShowDialog();
        }
    }
}