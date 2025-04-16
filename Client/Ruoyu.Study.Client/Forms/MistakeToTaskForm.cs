using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Service.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.Study.Client.Api;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeToTaskForm : Form
{
    private StuInfoDto _stuInfo;
    private Dictionary<string, MistakeDto> _selectedMistake;

    public MistakeToTaskForm()
    {
        InitializeComponent();
    }

    public void Init(Dictionary<string, MistakeDto> mistakes, StuInfoDto stuInfo)
    {
        _selectedMistake = mistakes;
        _stuInfo = stuInfo;
        this.dataGridView.DataSource = _selectedMistake.Values.ToList();
    }

    private void btn_Delete_Click(object sender, EventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0)
        {
            return;
        }

        if (this.dataGridView.SelectedRows[0].DataBoundItem is not MistakeDto selected)
        {
            return;
        }

        _selectedMistake.Remove(selected.Id);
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
        using var form = new ImageForm();
        form.HideAllButton();
        form.Text = $@"{_stuInfo.Name} {mistake.Date}";
        form.ShowImage(mistake.ImageData);
        form.ShowDialog(this);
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