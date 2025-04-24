using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Base;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeImageForm : ImageFormBase
{
    public MistakeImageForm()
    {
        InitializeComponent();
    }

    public MistakeDto Mistake { get; private set; }

    protected override void SetFormMinMaxSize()
    {
        base.SetFormMinMaxSize();
        MinimumSize = new System.Drawing.Size(160, 165);
    }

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
        DialogResult = DialogResult.OK;
        this.Close();
    }
}