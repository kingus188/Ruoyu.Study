using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Base;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeUpdateForm : ImageFormBase
{
    public MistakeUpdateForm()
    {
        InitializeComponent();
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        this.Text = $@"{student.Name} {mistake.Date}";
        this.ShowImageByBase64String(mistake.ImageData);
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {

    }
}