using Ruoyu.Client.Study.AdminTool.Forms;

namespace Ruoyu.Client.Study.AdminTool.Controls;

public partial class UclMistake : UserControl
{
    public UclMistake()
    {
        InitializeComponent();
    }

    private void btn_Add_Click(object sender, EventArgs e)
    {
        using var form = new MistakeForm();
        var stuId = this.uclStuList1.SelectedStudent.Id;
        form.Init(stuId);
        form.ShowDialog();
    }

    private void btn_Next_Click(object sender, EventArgs e)
    {

    }
}