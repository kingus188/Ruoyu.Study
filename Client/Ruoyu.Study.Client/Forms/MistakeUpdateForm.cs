using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using System.Collections.Generic;
using System.Linq;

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

        var logViewModelList = new List<ImgLogViewModel> { new ImgLogViewModel(mistake) };
        var imgLogs = MistakeImgApi.Logs(mistake.Id, student.Id);
        if (imgLogs is { Count: > 0 })
        {
            logViewModelList.AddRange(imgLogs.Select(p => new ImgLogViewModel(p)));
        }
        cbx_ImgLogs.DataSource = null;
        cbx_ImgLogs.DataSource = logViewModelList;
        cbx_ImgLogs.SelectedIndex = 0;
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {

    }

    private void cbx_ImgLogs_SelectedIndexChanged(object sender, System.EventArgs e)
    {
        if(cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel) return;

        this.ShowImageByBase64String(viewModel.Image);
    }

    private class ImgLogViewModel
    {
        public ImgLogViewModel(MistakeDto mistake)
        {
            Mistake = mistake;
        }

        public ImgLogViewModel(MistakeProcessLogDto dto)
        {
            LogItem = dto;
        }

        private MistakeDto Mistake { get; set; }

        private MistakeProcessLogDto LogItem { get; set; }

        public string Image
        {
            get
            {
                return Mistake != null ? Mistake.ImageData : LogItem.Image;
            }
        }

        public override string ToString()
        {
            return Mistake != null ? $"{Mistake.Date:yyyy-MM-dd HH:mm:ss}_原始图片" : $"{LogItem.Date:yyyy-MM-dd HH:mm:ss}_{ImageActions.GetName(LogItem.Action)}";
        }
    }
}