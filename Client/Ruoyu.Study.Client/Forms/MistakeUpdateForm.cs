using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Study.Client.Base;
using System.Collections.Generic;
using System.Drawing;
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

    protected override void SetMinMaxSize()
    {
        base.SetMinMaxSize();
        MinimumSize = new Size(534, 193);
    }

    public void ShowMistake(StuInfoDto student, MistakeDto mistake)
    {
        _stuInfo = student;
        _mistake = mistake;
        this.Text = $@"{student.Name} {mistake.Date}";

        _viewModels = [new ImgLogViewModel(mistake)];
        var imgLogs = MistakeImageApi.Logs(mistake.Id, student.Id);
        if (imgLogs is { Count: > 0 })
        {
            _viewModels.AddRange(imgLogs.Select(p => new ImgLogViewModel(p)));
        }

        cbx_ImgLogs.DataSource = null;
        cbx_ImgLogs.DataSource = _viewModels;
        cbx_ImgLogs.SelectedIndex = 0;

        if (mistake.Archived)
        {
            btn_Left.Enabled = false;
            btn_Right.Enabled = false;
            btn_Erase.Enabled = false;
            btn_Enhance.Enabled = false;
            btn_Upload.Enabled = false;
            btn_Commit.Enabled = false;
        }
    }

    private void cbx_ImgLogs_SelectedIndexChanged(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel) return;
        ShowMistakeImage(viewModel);
    }

    private void btn_Left_Click(object sender, System.EventArgs e)
    {
        TurnImage(true);
    }

    private void btn_Right_Click(object sender, System.EventArgs e)
    {
        TurnImage(false);
    }

    private void btn_Erase_Click(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel
            || viewModel.IsSource() == false)
        {
            MessageBox.Show(@"请选择原始错题记录");
            return;
        }

        var log = MistakeImageApi.Erase(new MistakeImgLogDto
        {
            MistakeId = viewModel.Mistake.Id
        }, _stuInfo.Id);
        AddNewImgLog(log);
    }

    private void btn_Enhance_Click(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel
            //|| viewModel.IsSource()
            || viewModel.IsLog() && viewModel.LogItem.Action == (int)MistakeImageApi.EnumImageAction.Enhance)
        {
            MessageBox.Show(@"请选择原始错题记录或笔迹抹除记录");
            return;
        }

        var log = MistakeImageApi.Enhance(new MistakeImgLogDto
        {
            MistakeId = _mistake.Id,
            ProcessLogId = viewModel.LogItem?.Id
        }, _stuInfo.Id);
        AddNewImgLog(log);
    }

    private void btn_Upload_Click(object sender, System.EventArgs e)
    {
        using var form = new ShowImageForm();
        form.Text = @"已经处理好的图片";
        form.OpenImageFileDialog();
        if (form.ShowDialogImage() != DialogResult.OK) return;

        var log = MistakeImageApi.Upload(_mistake.Id, form.ImageBytes.ToArray(), _stuInfo.Id);
        AddNewImgLog(log);
    }

    private void btn_Commit_Click(object sender, System.EventArgs e)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel)
        {
            MessageBox.Show(@"没有选择任何记录");
            return;
        }
        if (viewModel.IsSource())
        {
            MessageBox.Show(@"不能选择原始记录");
            return;
        }
        if (viewModel.IsLog() == false)
        {
            MessageBox.Show(@"请选择图片修改记录");
            return;
        }

        var success = MistakeImageApi.Accept(viewModel.LogItem.Id, _mistake.Id, _stuInfo.Id);
        DialogResult = success ? DialogResult.OK : DialogResult.Cancel;
        Close();
    }

    private void btn_Comments_Click(object sender, System.EventArgs e)
    {
        using var form = new CommentsForm();
        form.ButtonOkText = @"修改";
        if(!string.IsNullOrEmpty(_mistake.Comments))
        {
            form.Value = _mistake.Comments;
        }

        if (form.ShowDialog(this) != DialogResult.OK) return;

        var dto = new MistakeDto
        {
            Id = _mistake.Id,
            Comments = form.Value
        };
        var success = MistakeApi.Update(_stuInfo.Id, dto);
        if(success)
        {
            _mistake.Comments = dto.Comments;
        }
        else
        {
            MessageBox.Show(@"更新失败");
        }
    }

    private void TurnImage(bool isLeft)
    {
        if (cbx_ImgLogs.SelectedItem is not ImgLogViewModel viewModel || !viewModel.IsSource())
        {
            MessageBox.Show(@"请选择原始错题记录");
            return;
        }

        viewModel.Mistake.ImageData = isLeft
            ? MistakeImageApi.TurnLeft(viewModel.Mistake.Id, _stuInfo.Id)
            : MistakeImageApi.TurnRight(viewModel.Mistake.Id, _stuInfo.Id);
        ShowMistakeImage(viewModel);
    }

    private void ShowMistakeImage(ImgLogViewModel viewModel)
    {
        try
        {
            var img = viewModel.GetImage(_stuInfo);
            if (!string.IsNullOrEmpty(img))
            {
                ShowImageByBase64String(img);
            }
        }
        catch
        {
            MessageBox.Show(@"无图片信息");
        }
    }

    private void AddNewImgLog(MistakeProcessLogDto log)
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

        public MistakeDto Mistake { get; private set; }

        public MistakeProcessLogDto LogItem { get; private set; }

        public string GetImage(StuInfoDto stuInfo)
        {
            if (Mistake != null)
            {
                return Mistake.ImageData;
            }
            else if (string.IsNullOrEmpty(LogItem.Image))
            {
                var details = MistakeImageApi.LogDetail(LogItem.Id, stuInfo.Id);
                LogItem = details;
            }
            return LogItem.Image;
        }

        public bool IsSource()
        {
            return Mistake != null;
        }

        public bool IsLog()
        {
            return LogItem != null;
        }

        public override string ToString()
        {
            return Mistake != null ? $"{Mistake.Date:yyyy-MM-dd HH:mm:ss}_原始错题" : $"{LogItem.Date:yyyy-MM-dd HH:mm:ss}_{MistakeImageApi.GetName(LogItem.Action)}";
        }
    }
}