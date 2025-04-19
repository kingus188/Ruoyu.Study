using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclTeacherMistake : UserControl, IBusinessControl
{
    private const string SelectedButtonText = "已选";

    private StuInfoDto _stuInfo;
    private int _subject;

    private readonly Dictionary<string, MistakeDto> _mistakes = [];
    private readonly Dictionary<string, MistakeDto> _selectedMistake = [];


    public UclTeacherMistake()
    {
        InitializeComponent();
        this.btn_Selected.Text = SelectedButtonText;
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _stuInfo = stuInfo;
        _subject = subject;

        this.btn_More.Enabled = false;
        this.btn_Selected.Enabled = false;
        try
        {
            _mistakes.Clear();
            this.dataGridView.DataSource = null;
            GetMoreData();
        }
        finally
        {
            this.btn_More.Enabled = true;
            this.btn_Selected.Enabled = true;
        }
    }

    private List<MistakeDto> GetMoreData()
    {
        var data = WebApiClient.Instance.MistakeQuery(_stuInfo.Id, new QueryMistakeDto
        {
            Archived = true,
            TackCount = 5,
            SubjectId = _subject,
            Before = _mistakes.Values.LastOrDefault()?.Date ?? DateTime.Now
        });

        if (data is not { Count: > 0 }) return data;

        var newData = data.Where(item => _mistakes.TryAdd(item.Id, item)).ToList();

        if (newData.Count <= 0) return newData;

        this.dataGridView.DataSource = null;
        this.dataGridView.DataSource = _mistakes.Values.ToList();
        return newData;
    }

    private void UpdateSelectedButtonText()
    {
        if (_selectedMistake.Count > 0)
        {
            this.btn_Selected.Text = $@"{SelectedButtonText}({_selectedMistake.Count})";
        }
        else
        {
            this.btn_Selected.Text = SelectedButtonText;
        }
    }

    private void btn_More_Click(object sender, EventArgs e)
    {
        var data = GetMoreData();
        if (data == null || data.Count < 1)
        {
            MessageBox.Show(@"无更多数据");
        }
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
        form.ButtonOkText = "重做";
        form.ShowMistake(_stuInfo, mistake);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            _selectedMistake.TryAdd(mistake.Id, mistake);
        }
        UpdateSelectedButtonText();
    }

    private void btn_Selected_Click(object sender, EventArgs e)
    {
        if (_selectedMistake.Count <= 0) return;

        using var form = new TaskItemListForm();
        form.Init(this._selectedMistake, _stuInfo);
        form.ShowDialog(this);
        UpdateSelectedButtonText();
    }
}