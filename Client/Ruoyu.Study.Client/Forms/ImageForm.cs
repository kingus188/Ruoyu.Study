namespace Ruoyu.Study.Client.Forms;

public partial class ImageForm : ImageFormBase
{
    public ImageForm()
    {
        InitializeComponent();
    }

    public bool ButtonSelectVisible
    {
        get => this.btn_Select.Visible;
        set => this.btn_Select.Visible = value;
    }

    public string ButtonSelectText
    {
        get => this.btn_Select.Text;
        set => this.btn_Select.Text = value;
    }

    public bool ButtonSourceVisible
    {
        get => this.btn_Source.Visible;
        set => btn_Source.Visible = value;
    }

    public string ButtonSourceText
    {
        get => this.btn_Source.Text;
        set => btn_Source.Text = value;
    }

    public bool ButtonWrongVisible
    {
        get => this.btn_Wrong.Visible;
        set => this.btn_Wrong.Visible = value;
    }

    public string ButtonWrongText
    {
        get => this.btn_Wrong.Text;
        set => this.btn_Wrong.Text = value;
    }

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    public string Comments { get; private set; }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        using var openFileDialog = new OpenFileDialog();
        openFileDialog.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (openFileDialog.ShowDialog() != DialogResult.OK) return;

        ShowImageByPath(openFileDialog.FileName);
    }

    private void btn_Source_Click(object sender, EventArgs e)
    {

    }

    private void btn_Wrong_Click(object sender, EventArgs e)
    {
        using var form = new CommentsForm();
        form.Text = @"错误原因";
        form.DefaultValue = @"如果有必要，可以写下错误原因";
        form.ButtonOkText = @"提交";
        if (form.ShowDialog() == DialogResult.OK)
        {
            if (!string.IsNullOrEmpty(form.Value))
            {
                Comments = form.Value;
            }
            this.DialogResult = DialogResult.Yes;
            this.Close();
        }
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
        this.Close();
    }
}