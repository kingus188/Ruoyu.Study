using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using Ruoyu.Client.Study.AdminTool.Api;

namespace Ruoyu.Client.Study.AdminTool.Controls;

public partial class UclPerformance : UserControl
{
    public UclPerformance()
    {
        InitializeComponent();
        LoadSubject();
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

        var message = $"{txt_StudentName.Text} {dtp_Date.Value:yyyy-MM-dd} {cbx_Correct.Text}";
        if (MessageBox.Show(message, "", MessageBoxButtons.YesNo) != DialogResult.Yes)
        {
            return;
        }

        WebApiClient.Instance.AddPerformance(new AddPerformanceDto
        {
            StudentId = txt_StudentId.Text,
            Subject = 1,
            Date = dtp_Date.Value.Date.ToUniversalTime(),
            QuestionId = "111111",
            Correct = true,
            Answer = new List<byte> { 0, 1, 0, 1, 0, 0, 1 }.ToArray()
        });

        RefreshList();

        //WebApiClient.Instance.DeletePerformance(new DeletePerformanceDto
        //{
        //    StudentId = txt_StudentId.Text,
        //    PerformanceId = "20240130154633955"
        //});

        WebApiClient.Instance.UpdatePerformance(new UpdatePerformanceDto
        {
            StudentId = txt_StudentId.Text,
            Id = "20240130161842073",
            Subject = 0,
            Date = DateTime.UtcNow,
            QuestionId = "123456",
            Correct = false,
            Answer = new List<byte> { 0, 0, 0, 0, 0, 0, 1 }.ToArray()
        });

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

    private void LoadSubject()
    {
        try
        {
            cbx_Subject.SelectedIndex = 0;
            var subjects = WebApiClient.Instance.GetSubjects();
            foreach (var item in subjects)
            {
                cbx_Subject.Items.Add(item);
            }
        }
        catch
        {
            // ignore
        }
    }
}