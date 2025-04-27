using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Forms;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclQuestion : UserControl, IBusinessControl
{
    private StuInfoDto _stuInfo;
    private int _subject;

    public UclQuestion()
    {
        InitializeComponent();
    }

    public void Init(LoginStatus loginStatus, StuInfoDto stuInfo, int subject)
    {
        _stuInfo = stuInfo;
        _subject = subject;

        dataGridView.DataSource = null;
    }

    private void btn_Query_Click(object sender, System.EventArgs e)
    {
        var response = LibraryApi.Query(_stuInfo.Grade, _subject, new QueryQuestionDto());
        if (response?.Items == null || response.Items.Count < 1) return;

        dataGridView.DataSource = response.Items;
    }

    private void dataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        if (this.dataGridView.SelectedRows.Count <= 0
            || this.dataGridView.SelectedRows[0].DataBoundItem is not QuestionDto selected)
        {
            return;
        }

        using var form = new QuestionForm();
        form.ShowQuestion(_stuInfo.Grade, _subject, selected.Id);
    }
}