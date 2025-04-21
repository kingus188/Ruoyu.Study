using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class QuestionForm : ImageFormBase
{
    public QuestionForm()
    {
        InitializeComponent();
    }

    public DialogResult ShowQuestion(int grade, int subject, string id)
    {
        var question = WebApiClient.Instance.GetQuestion(grade, subject, id);
        this.ShowImageByBase64String(question.Picture);
        return this.ShowDialog();
    }
}