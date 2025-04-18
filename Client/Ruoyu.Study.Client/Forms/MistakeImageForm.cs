using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeImageForm : ImageFormBase
{
    public MistakeImageForm()
    {
        InitializeComponent();
        this.StartPosition = FormStartPosition.CenterParent;
    }

    public MistakeDto Mistake { get; private set; }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        Mistake = mistake;
        this.Text = $@"{student.Name} {mistake.Date}";
        this.ShowImageByBase64String(mistake.ImageData);
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
        this.Close();
    }
}