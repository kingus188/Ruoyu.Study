using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class CommentsForm : Form
{
    public CommentsForm()
    {
        InitializeComponent();
        this.btn_Ok.Focus();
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

    public string Value
    {
        get => this.textBox.Text.Trim() == _defaultValue ? string.Empty : this.textBox.Text;
        set => this.textBox.Text = value;
    }

    public void HideAllButton()
    {
        this.btn_Ok.Visible = false;
        this.pal_buttom.Hide();
        this.pal_buttom.Height = 0;
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
        Close();
    }

    private void textBox_MouseDown(object sender, MouseEventArgs e)
    {
        if(this.textBox.Text == DefaultValue)
        {
            this.textBox.Text = string.Empty;
        }
    }
}