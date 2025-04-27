using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class QuestionUploadForm : ImageFormBase
{
    public QuestionUploadForm()
    {
        InitializeComponent();
    }

    public DialogResult OpenFileShowDialog(int subject, int grade)
    {
        var file = OpenFile();
        if (string.IsNullOrEmpty(file))
        {
            this.Close();
            return DialogResult.Cancel;
        }

        var title = ($"{SubjectApi.GetSubjectName(subject)} - {GradeApi.GetGradeName(grade)}");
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

    private void btn_Select_Click(object sender, System.EventArgs e)
    {
        var file = OpenFile();
        if (string.IsNullOrEmpty(file)) return;

        ShowImageByPath(file);
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {
        if (ImageBytes == null || ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择图片");
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}