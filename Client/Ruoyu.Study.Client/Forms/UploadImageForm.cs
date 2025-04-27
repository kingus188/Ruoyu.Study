using Ruoyu.App.Dto;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using System;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class UploadImageForm : ImageFormBase
{
    public UploadImageForm()
    {
        InitializeComponent();
    }

    protected override void SetFormMinMaxSize()
    {
        base.SetFormMinMaxSize();
        MinimumSize = new System.Drawing.Size(210, 140);
    }

    public DialogResult OpenFileShowDialog(int subject = 0, int grade = 0, StuInfoDto stu = null)
    {
        var file = OpenFile();
        if (string.IsNullOrEmpty(file))
        {
            DialogResult = DialogResult.Cancel;
            this.Close();
        }


        var title = string.Empty;
        if (stu != null)
        {
            title = $"{stu.Name} - ";
        }
        if(subject > 0 && grade > 0)
        {
            title += ($"{SubjectApi.GetSubjectName(subject)} - {GradeApi.GetGradeName(grade)}");
        }
        Text = title;

        ShowImageByPath(file);
        return this.ShowDialog();
    }

    private static string OpenFile()
    {
        using var dlg = new OpenFileDialog();
        dlg.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (dlg.ShowDialog() != DialogResult.OK
            || string.IsNullOrEmpty(dlg.FileName)
            || !File.Exists(dlg.FileName))
        {
            return null;
        }
        return dlg.FileName;
    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        var file = OpenFile();
        if (string.IsNullOrEmpty(file)) return;

        ShowImageByPath(file);
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if(ImageBytes == null || ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择图片");
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}