using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using Ruoyu.Client.Study.AdminTool.Api;
using Ruoyu.Client.Study.AdminTool.Forms;

namespace Ruoyu.Client.Study.AdminTool.Controls;

public partial class UclPerformance : UserControl
{
    private byte[] _imageBytes;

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
            var errorMsg = "Please select user.";
            MessageBox.Show(errorMsg);
            return;
        }

        if (_imageBytes == null)
        {
            var errorMsg = "Please set image.";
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
            Subject = cbx_Subject.SelectedIndex,
            Date = dtp_Date.Value.Date.ToUniversalTime(),
            Correct = cbx_Correct.Checked,
            Answer = _imageBytes,
            QuestionId = txt_QuestionId.Text
        });

        cbx_Correct.Checked = false;
        _imageBytes = null;
        txt_QuestionId.Text = string.Empty;

        btn_Add.Enabled = false;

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

    private void LoadSubject()
    {
        try
        {
            cbx_Subject.Items.Clear();

            var subjects = WebApiClient.Instance.GetSubjects();
            foreach (var item in subjects)
            {
                cbx_Subject.Items.Add(item);
            }

            if (cbx_Subject.Items.Count > 0)
            {
                cbx_Subject.SelectedIndex = 0;
            }
        }
        catch
        {
            // ignore
        }
    }

    private void btn_OpenImage_Click(object sender, EventArgs e)
    {
        using var openFileDlg = new OpenFileDialog();
        if (openFileDlg.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        txt_ImagePath.Text = openFileDlg.FileName;
        if (File.Exists(txt_ImagePath.Text) == false)
        {
            return;
        }

        using var fs = new FileStream(txt_ImagePath.Text, FileMode.Open);
        var len = (int)fs.Length;
        var buf = new byte[len];
        var reads = fs.Read(buf, 0, len);
        if (reads != len)
        {
            throw new ApplicationException("Read file failed.");
        }

        _imageBytes = buf;
    }

    private void btn_ShowImage_Click(object sender, EventArgs e)
    {
        if (_imageBytes != null)
        {
            using var imageForm = new ImageForm();
            imageForm.ShowImage(_imageBytes);
            imageForm.ShowDialog();
        }
    }

    private void btn_Update_Click(object sender, EventArgs e)
    {
        //WebApiClient.Instance.UpdatePerformance(new UpdatePerformanceDto
        //{
        //    StudentId = txt_StudentId.Text,
        //    Id = "20240130161842073",
        //    Subject = 0,
        //    Date = DateTime.UtcNow,
        //    QuestionId = "123456",
        //    Correct = false,
        //    Answer = new List<byte> { 0, 0, 0, 0, 0, 0, 1 }.ToArray()
        //});
    }

    private void btn_Delete_Click(object sender, EventArgs e)
    {
        //WebApiClient.Instance.DeletePerformance(new DeletePerformanceDto
        //{
        //    StudentId = txt_StudentId.Text,
        //    PerformanceId = "20240130154633955"
        //});
    }
}