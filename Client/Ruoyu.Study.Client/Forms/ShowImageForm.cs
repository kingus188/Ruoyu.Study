using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class ShowImageForm : ImageFormBase
{
    public ShowImageForm()
    {
        InitializeComponent();
    }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    protected override void SetMinMaxSize()
    {
        base.SetMinMaxSize();
        MinimumSize = new System.Drawing.Size(200, 150);
    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        OpenImageFileDialog();
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        if (ImageBytes == null || ImageBytes.Count < 1)
        {
            MessageBox.Show(@"请选择图片");
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    #region Public method

    public void SetTitle(int subject, int grade, StuInfoDto stu = null)
    {
        var title = string.Empty;
        if (stu != null)
        {
            title = $"{stu.Name} - ";
        }
        title += $"{SubjectApi.GetSubjectName(subject)} - {GradeApi.GetGradeName(grade)}";
        this.Text = title;
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        this.btn_Select.Visible = false;
        this.Text = $@"{student.Name} {mistake.Date}";

        DataSourceItemObj = mistake;
        this.ShowImageByBase64String(mistake.ImageData);
    }

    public void ShowQuestion(int subject, int grade, string id)
    {
        this.btn_Select.Visible = false;
        SetTitle(subject, grade);

        var question = LibraryApi.Get(grade, subject, id);
        DataSourceItemObj = question;
        this.ShowImageByBase64String(question.Picture);
    }

    #endregion
}