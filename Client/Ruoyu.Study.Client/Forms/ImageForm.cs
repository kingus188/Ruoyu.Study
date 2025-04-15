namespace Ruoyu.Study.Client.Forms;

public partial class ImageForm : Form
{
    public ImageForm()
    {
        InitializeComponent();
    }

    public void HideButton()
    {
        this.pal_buttom.Hide();
        this.pal_buttom.Height = 0;
    }

    public void SetOkButtonText(string text)
    {
        this.btn_Ok.Text = text;
    }

    public void ShowImage(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        ShowImage(bytes);
    }

    public void ShowImage(byte[] bytes)
    {
        if (picBox.Image != null)
        {
            picBox.Image.Dispose();
            picBox.Image = null;
        }

        using var ms = new MemoryStream();
        ms.Write(bytes, 0, bytes.Length);
        picBox.Image = Image.FromStream(ms);
        picBox.Height = picBox.Image.Height;
        picBox.Width = picBox.Image.Width;

        if(pal_Content.Height > picBox.Height)
        {
            this.Height = this.Height - (pal_Content.Height - picBox.Height);
        }
        if (pal_Content.Width > picBox.Width)
        {
            this.Width = this.Width - (pal_Content.Width - picBox.Width);
        }
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
    }
}