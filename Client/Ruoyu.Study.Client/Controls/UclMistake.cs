using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclMistake : UserControl, IBusinessControl
{
    private LoginStatus _loginStatus;
    private StuInfoDto _stuInfo;
    private int _subject;
    private readonly Dictionary<string, MistakeDto> _mistakes = [];
    private readonly QueryMistakeDto _queryCondition = new QueryMistakeDto
    {
        TackCount = 5,
    };

    private readonly Dictionary<string, MistakeDto> _selectedMistake = [];

    public UclMistake()
    {
        InitializeComponent();
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _loginStatus = loginStatus;
        _stuInfo = stuInfo;
        _subject = subject;
        _queryCondition.SubjectId = _subject;

        if (_loginStatus.IsTeacher())
        {
            SetQueryArchived(true);
        }
        else
        {
            btn_Function.Visible = false;
        }

        btn_More.Enabled = false;
        btn_Function.Enabled = false;
        try
        {
            ReloadData();
        }
        finally
        {
            btn_More.Enabled = true;
            btn_Function.Enabled = true;
        }
    }

    private void SetQueryArchived(bool value)
    {
        _queryCondition.Archived = value;
        dataGridView.DataSource = null;
    }

    private void ReloadData()
    {
        _mistakes.Clear();
        dataGridView.DataSource = null;
        TyrShowMoreMistake();
    }

    private bool TyrShowMoreMistake()
    {
        _queryCondition.Before = _mistakes.Values.LastOrDefault()?.Date ?? DateTime.Now;
        var data = WebApiClient.Instance.MistakeQuery(_stuInfo.Id, _queryCondition);

        if (data is not { Count: > 0 }) return false;
        var added = data.Count(item => _mistakes.TryAdd(item.Id, item));
        if(added <= 0) return false;

        this.dataGridView.DataSource = null;
        this.dataGridView.DataSource = _mistakes.Values.ToList();
        return true;

    }

    private void btn_More_Click(object sender, EventArgs e)
    {
        if (!TyrShowMoreMistake())
        {
            MessageBox.Show(@"无更多数据");
        }
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0
            || this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
        {
            return;
        }

        var mistake = WebApiClient.Instance.MistakeDetail(selected.Id, _stuInfo.Id, true);

        if (_loginStatus.IsTeacher())
        {
            TeacherCheckMistake(mistake);
        }
        else
        {
            ParentUpdateMistake(mistake);
        }
    }

    private void btn_Function_Click(object sender, EventArgs e)
    {
        if (_loginStatus.IsTeacher())
        {
            TeacherCreateTask();
        }
    }

    #region Teacher

    private void TeacherCreateTask()
    {
        if (_selectedMistake.Count <= 0) return;
        if (!_loginStatus.IsTeacher()) return;

        using var form = new TaskItemListForm();
        form.Init(this._selectedMistake, _stuInfo);
        form.ShowDialog(this);
        UpdateSelectedButtonText();
    }

    private void TeacherCheckMistake(MistakeDto mistake)
    {
        if(mistake == null) return;
        if (!_loginStatus.IsTeacher()) return;

        using var form = new MistakeImageForm();
        form.ButtonOkText = "重做";
        form.ShowMistake(_stuInfo, mistake);
        if (form.ShowDialog(this) != DialogResult.OK) return;

        _selectedMistake.TryAdd(mistake.Id, mistake);
        UpdateSelectedButtonText();
    }

    private void UpdateSelectedButtonText()
    {
        var count = _selectedMistake.Count > 0 ? $"({_selectedMistake.Count})" : string.Empty;
        btn_Function.Text = $@"已选{count}";
    }

    #endregion

    #region Parent

    private void ParentUpdateMistake(MistakeDto mistake)
    {
        if (mistake == null) return;
        if (_loginStatus.IsTeacher()) return;

        using var form = new MistakeUpdateForm();
        form.ShowMistake(_stuInfo, mistake);
        if (form.ShowDialog(this) != DialogResult.OK) return;

        ReloadData();
    }

    #endregion
}