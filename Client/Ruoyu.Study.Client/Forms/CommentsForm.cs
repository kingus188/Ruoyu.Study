namespace Ruoyu.Study.Client.Forms;

public partial class CommentsForm : Form
{
    public CommentsForm()
    {
        InitializeComponent();
        this.pal_buttom.Focus();
    }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    private string _defaultValue;
    public string DefaultValue
    {
        get => _defaultValue;
        set
        {
            _defaultValue = value;
            this.textBox.Text = _defaultValue;
        }
    }

    public string Value => this.textBox.Text.Trim() == _defaultValue ? string.Empty : this.textBox.Text;

    private void textBox_Enter(object sender, EventArgs e)
    {
        this.textBox.Text = string.Empty;
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
        Close();
    }
}