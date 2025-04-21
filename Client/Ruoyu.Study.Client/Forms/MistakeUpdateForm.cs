using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeUpdateForm : ImageFormBase
{
    private MistakeDto _mistake;

    public MistakeUpdateForm()
    {
        InitializeComponent();
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        _mistake = mistake;

        this.Text = $@"{student.Name} {mistake.Date}";
        this.ShowImageByBase64String(mistake.ImageData);

        var imgLogs = MistakeApiClient.ImageLogs(mistake.Id, student.Id);
        if (imgLogs is not { Count: > 0 }) return;
        var logViewModelList = new List<MistakeImgLogViewModel> { new MistakeImgLogViewModel(mistake) };
        logViewModelList.AddRange(imgLogs.Select(p => new MistakeImgLogViewModel(p)));
        cbx_ImgLogs.DataSource = null;
        cbx_ImgLogs.DataSource = logViewModelList;
        cbx_ImgLogs.SelectedIndex = 0;
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {

    }

    private void cbx_ImgLogs_SelectedIndexChanged(object sender, System.EventArgs e)
    {
        if(cbx_ImgLogs.SelectedItem is not MistakeImgLogViewModel viewModel) return;

        if(viewModel.Item is null)
        {
            this.ShowImageByBase64String(_mistake.ImageData);
        }
        else
        {
            this.ShowImageByBase64String(viewModel.Item.Image);
        }
    }
}

internal class MistakeImgLogViewModel
{
    public MistakeImgLogViewModel(MistakeDto mistake)
    {
        Alias = $"{mistake.Date:yyyy-MM-dd HH:mm:ss}_原始图片";
    }

    public MistakeImgLogViewModel(MistakeProcessLogDto dto)
    {
        Item = dto;
        Alias = $"{Item.Date:yyyy-MM-dd HH:mm:ss}_{ImageActions.GetName(Item.Action)}";
    }

    public string Alias { get; private set; }

    public MistakeProcessLogDto Item { get; private set; }

    public override string ToString()
    {
        return Alias;
    }
}