using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using Ruoyu.Client.Study.AdminTool.Api;

namespace Ruoyu.Client.Study.AdminTool.Controls;

public partial class UclPerformance : UserControl
{
    public UclPerformance()
    {
        InitializeComponent();
        cbx_Pool.SelectedIndex = 0;
        dtp_Date.Value = DateTime.Now;
        uclStudentList.OnStudentSelected += UclStudentList_OnStudentSelected;
    }

    private void UclStudentList_OnStudentSelected(object sender, EventArgs e)
    {
        RefreshList();
    }

    private void btn_Refresh_Click(object sender, EventArgs e)
    {
        RefreshList();
    }

    private void btn_Add_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(txt_StudentId.Text))
        {
            var errorMsg = "Select user first.";
            MessageBox.Show(errorMsg);
            return;
        }

        var message = $"{txt_StudentName.Text} {dtp_Date.Value:yyyy-MM-dd} {txt_Type.Text}";
        message += $"{cbx_Pool.Text} {cbx_Distance.Text} {cbx_Style.Text} {txt_Time.Text}";
        if (MessageBox.Show(message, "", MessageBoxButtons.YesNo) != DialogResult.Yes)
        {
            return;
        }

        var dto = new PerformanceDto
        {
            StudentId = txt_StudentId.Text,
            Date = dtp_Date.Value.Date,
            //Type = txt_Type.Text,
            //Pool = cbx_Pool.Text,
            //Distance = int.Parse(cbx_Distance.Text),
            //Style = cbx_Style.Text,
            //Time = txt_Time.Text,
        };
        WebApiClient.Instance.AddPerformance(dto);
        RefreshList();
    }

    private void RefreshList()
    {
        if (uclStudentList.SelectedStudent == null)
        {
            return;
        }

        txt_StudentId.Text = uclStudentList.SelectedStudent.StuId;
        txt_StudentName.Text = uclStudentList.SelectedStudent.Name;

        dgv_PerformanceList.DataSource = null;
        var ret = WebApiClient.Instance.GetPerformance(uclStudentList.SelectedStudent.StuId);
        if (ret is { Count: > 0 })
        {
            dgv_PerformanceList.DataSource = ret;
        }
    }
}