using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeUpdateForm : ImageFormBase
{
    private StuInfoDto _stuInfo;
    private MistakeDto _mistake;
    private List<ImgLogViewModel> _viewModels;

    public MistakeUpdateForm()
    {
        InitializeComponent();
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        _stuInfo = student;
        _mistake = mistake;
        this.Text = $@"{student.Name} {mistake.Date}";

        _viewModels = [new ImgLogViewModel(mistake)];
        var imgLogs = MistakeImgApi.Logs(mistake.Id, student.Id);
        if (imgLogs is { Count: > 0 })
        {
            _viewModels.AddRange(imgLogs.Select(p => new ImgLogViewModel(p)));
        }

        cbx_ImgLogs.DataSource = null;
        cbx_ImgLogs.DataSource = _viewModels;
        cbx_ImgLogs.SelectedIndex = 0;
    }

    private void cbx_ImgLogs_SelectedIndexChanged(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel) return;
        try
        {
            var img = viewModel.GetImage(_stuInfo);
            if (!string.IsNullOrEmpty(img))
            {
                this.ShowImageByBase64String(img);
            }
        }
        catch
        {
            MessageBox.Show(@"无图片信息");
        }
    }

    private void btn_Select_Click(object sender, System.EventArgs e)
    {
        using var dlg = new OpenFileDialog();
        dlg.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (dlg.ShowDialog() != DialogResult.OK
            || string.IsNullOrEmpty(dlg.FileName)
            || !File.Exists(dlg.FileName))
        {
            return;
        }

        var log = MistakeImgApi.Upload(_mistake.Id, File.ReadAllBytes(dlg.FileName), _stuInfo.Id);
        AddNewLog(log);
    }

    private void btn_Ok_Click(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel { Mistake: null } viewModel)
        {
            MessageBox.Show(@"不能选择原始记录");
            return;
        }
        if (viewModel.LogItem is null)
        {
            MessageBox.Show(@"请选择图片修改记录");
            return;
        }

        var success = MistakeImgApi.Accept(viewModel.LogItem.Id, _mistake.Id, _stuInfo.Id);
        DialogResult = success ? DialogResult.OK : DialogResult.Cancel;
        Close();
    }

    private void AddNewLog(MistakeProcessLogDto log)
    {
        if (log == null) return;
        _viewModels.Add(new ImgLogViewModel(log));
        cbx_ImgLogs.DataSource = null;
        cbx_ImgLogs.DataSource = _viewModels;
        cbx_ImgLogs.SelectedIndex = _viewModels.Count - 1;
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

        public MistakeDto Mistake { get; set; }

        public MistakeProcessLogDto LogItem { get; set; }

        public string GetImage(StuInfoDto stuInfo)
        {
            if (Mistake != null)
            {
                return Mistake.ImageData;
            }
            else if (string.IsNullOrEmpty(LogItem.Image))
            {
                var details = MistakeImgApi.Log(LogItem.Id, stuInfo.Id);
                LogItem = details;
            }
            return LogItem.Image;
        }

        public override string ToString()
        {
            return Mistake != null ? $"{Mistake.Date:yyyy-MM-dd HH:mm:ss}_原始图片" : $"{LogItem.Date:yyyy-MM-dd HH:mm:ss}_{ImageActions.GetName(LogItem.Action)}";
        }
    }
}