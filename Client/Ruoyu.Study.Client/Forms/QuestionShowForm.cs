using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Study.Client.Base;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class QuestionShowForm : ImageFormBase
{
    public QuestionShowForm()
    {
        InitializeComponent();
    }

    protected override void SetFormMinMaxSize()
    {
        base.SetFormMinMaxSize();
        MinimumSize = new System.Drawing.Size(160, 165);
    }

    public DialogResult ShowQuestion(int grade, int subject, string id)
    {
        var question = LibraryApi.Get(grade, subject, id);
        this.ShowImageByBase64String(question.Picture);
        return this.ShowDialog();
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {
        DialogResult = DialogResult.OK;
        Close();
    }
}