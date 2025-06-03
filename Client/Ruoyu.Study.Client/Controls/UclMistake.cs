using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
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

    private Dictionary<string, MistakeDto> _mistakes = [];
    private readonly QueryMistakeDto _queryCondition = new()
    {
        TackCount = 5,
    };

    private readonly Dictionary<string, MistakeDto> _selected = [];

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
            cbx_Archived.Visible = false;
            btn_Function.Text = @"已选";
            btn_Delete.Visible = false;
        }
        else if (_loginStatus.IsParent())
        {
            SetQueryArchived(false);
            btn_Function.Text = @"上传错题";
        }

        SetControllerEnable(false);
        try
        {
            ReloadData();
        }
        finally
        {
            SetControllerEnable(true);
        }
    }

    private void SetControllerEnable(bool enable)
    {
        btn_More.Enabled = enable;
        btn_Function.Enabled = enable;
        cbx_Archived.Enabled = enable;
    }

    private void SetQueryArchived(bool value)
    {
        _queryCondition.Archived = value;
        dataGridView.DataSource = null;
    }

    private void ReloadData()
    {
        dataGridView.DataSource = null;
        _mistakes = new Dictionary<string, MistakeDto>();
        TyrShowMoreMistake();
    }

    private bool TyrShowMoreMistake()
    {
        SetControllerEnable(false);
        try
        {
            _queryCondition.Before = _mistakes.Values.LastOrDefault()?.Date ?? DateTime.Now.AddMinutes(10);
            var data = MistakeApi.Query(_stuInfo.Id, _queryCondition);

            if (data is not { Count: > 0 }) return false;
            var added = data.Count(item => _mistakes.TryAdd(item.Id, item));
            if (added <= 0) return false;

            this.dataGridView.DataSource = null;
            this.dataGridView.DataSource = _mistakes.Values.ToList();
            return true;
        }
        finally
        {
            SetControllerEnable(true);
        }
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

        var mistake = MistakeApi.Detail(selected.Id, _stuInfo.Id, true);

        if (_loginStatus.IsTeacher())
        {
            TeacherCheckMistake(mistake);
        }
        else if (_loginStatus.IsParent())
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
        else if (_loginStatus.IsParent())
        {
            ParentAddMistake();
        }
    }

    private void btn_Delete_Click(object sender, EventArgs e)
    {
        if(!_loginStatus.IsParent()) { return; }
        if (this.dataGridView.SelectedRows.Count <= 0
            || this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
        {
            return;
        }
        if(selected.Archived)
        {
            MessageBox.Show(@"已归档错题不允许删除");
        }

        if (MessageBox.Show(@"确定要删除此错题吗？", @"确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            != DialogResult.Yes)
        {
            return;
        }

        var ret = MistakeApi.Delete(_stuInfo.Id, selected.Id);
        if (ret)
        {
            ReloadData();
        }
        else
        {
            MessageBox.Show(@"删除失败");
        }
    }

    private void cbx_Archived_CheckedChanged(object sender, EventArgs e)
    {
        SetQueryArchived(cbx_Archived.Checked);
        SetControllerEnable(false);
        try
        {
            ReloadData();
        }
        finally
        {
            SetControllerEnable(true);
        }
    }

    #region Teacher

    private void TeacherCreateTask()
    {
        if (_selected.Count <= 0) return;
        if (!_loginStatus.IsTeacher()) return;

        using var form = new TaskDetailsForm();
        form.Init(_selected, _stuInfo, _subject);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            MessageBox.Show(@"任务添加成功");
        }
        UpdateSelectedButtonText();
    }

    private void TeacherCheckMistake(MistakeDto mistake)
    {
        if (mistake == null || !_loginStatus.IsTeacher())
        {
            MessageBox.Show(@"无效操作");
            return;
        }

        using var form = new ShowImageForm();
        form.ButtonOkText = "重做";
        form.ShowMistake(_stuInfo, mistake);
        if (form.ShowDialogImage(this) != DialogResult.OK) return;

        _selected.TryAdd(mistake.Id, mistake);
        UpdateSelectedButtonText();
    }

    private void UpdateSelectedButtonText()
    {
        var count = _selected.Count > 0 ? $"({_selected.Count})" : string.Empty;
        btn_Function.Text = $@"已选{count}";
    }

    #endregion

    #region Parent

    private void ParentUpdateMistake(MistakeDto mistake)
    {
        if (mistake == null || _loginStatus.IsTeacher())
        {
            MessageBox.Show(@"无效操作");
            return;
        }

        using var form = new MistakeUpdateForm();
        form.ShowMistake(_stuInfo, mistake);
        if(form.ShowDialog(this) == DialogResult.OK)
        {
            ReloadData();
        }
        else
        {
            if (_mistakes.ContainsKey(mistake.Id))
            {
                _mistakes[mistake.Id] = mistake;
            }
            this.dataGridView.DataSource = null;
            this.dataGridView.DataSource = _mistakes.Values.ToList();
        }
    }

    private void ParentAddMistake()
    {
        if (_loginStatus.IsTeacher()) return;
        using var form = new ShowImageForm();
        form.SetTitle(_subject, _stuInfo.Grade, _stuInfo);
        form.OpenImageFileDialog();
        if (form.ShowDialogImage() != DialogResult.OK) return;

        var success = MistakeApi.Commit(_stuInfo.Id, new AddMistakeDto
        {
            SubjectId = _subject,
            Grade = _stuInfo.Grade,
            ImageData = Convert.ToBase64String(form.ImageBytes.ToArray())
        });
        if (!success)
        {
            MessageBox.Show(@"上传失败");
        }
        else
        {
            ReloadData();
        }
    }

    #endregion
}