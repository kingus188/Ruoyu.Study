using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms.Question;

public partial class WeightEditForm : Form
{
    private readonly QuestionKnowledgeTag _tag;
    public double Weight { get; private set; }

    public WeightEditForm(QuestionKnowledgeTag tag)
    {
        _tag = tag ?? throw new ArgumentNullException(nameof(tag));
        InitializeComponent();
        InitializeData();
    }

    private void InitializeData()
    {
        lblKnowledgeName.Text = _tag.KnowledgeName;
        numericWeight.Value = (decimal)_tag.Weight;
    }

    private void btnOK_Click(object sender, EventArgs e)
    {
        Weight = (double)numericWeight.Value;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void btnCancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }
}
