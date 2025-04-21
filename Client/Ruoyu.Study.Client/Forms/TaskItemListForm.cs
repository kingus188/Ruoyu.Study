using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class TaskItemListForm : Form
{
    private StuInfoDto _stuInfo;
    private Dictionary<string, MistakeDto> _selectedMistake;

    public TaskItemListForm()
    {
        InitializeComponent();
    }

    public void Init(Dictionary<string, MistakeDto> mistakes, StuInfoDto stuInfo)
    {
        _stuInfo = stuInfo;
        _selectedMistake = mistakes;
        this.dataGridView.DataSource = null;
        this.dataGridView.DataSource = _selectedMistake.Values.ToList();
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0)
        {
            return;
        }

        if (this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
        {
            return;
        }

        var mistake = WebApiClient.Instance.MistakeDetail(selected.Id, _stuInfo.Id, true);

        using var form = new MistakeImageForm();
        form.ButtonOkText = @"删除";
        form.ShowMistake(_stuInfo, mistake);
        if (form.ShowDialog(this) != DialogResult.OK) return;

        _selectedMistake.Remove(form.Mistake.Id);
        this.dataGridView.DataSource = null;
        this.dataGridView.DataSource = _selectedMistake.Values.ToList();
    }

    private void btn_Commit_Click(object sender, EventArgs e)
    {
        if (_selectedMistake.Count <= 0) return;

        var mistakeIdList = _selectedMistake.Values.Select(x => x.Id).ToList();
        var taskId = WebApiClient.Instance.MistakeRedo(mistakeIdList, _stuInfo.Id);
        if(!string.IsNullOrEmpty(taskId))
        {
            _selectedMistake.Clear();
        }
        this.Close();
    }
}