using System.Drawing.Imaging;

namespace Ruoyu.Study.Client.Forms;

public partial class ImageForm : Form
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

    public string ButtonOkText
    {
        get => this.btn_Ok.Text;
        set => this.btn_Ok.Text = value;
    }

    public string ButtonSelectText
    {
        get => this.btn_Select.Text;
        set => this.btn_Select.Text = value;
    }

    public void HideAllButton()
    {
        this.btn_Ok.Visible = false;
        this.btn_Select.Visible = false;
        this.pal_buttom.Hide();
        this.pal_buttom.Height = 0;
    }

    public byte[] ImageData { get; private set; }

    public void ShowImage(string base64)
    {
        if (string.IsNullOrEmpty(base64)) return;
        var bytes = Convert.FromBase64String(base64);
        ShowImage(bytes);
    }

    public void ShowImage(byte[] bytes)
    {
        ImageData = bytes;

        this.pal_Content.Dock = DockStyle.Fill;
        this.pal_Content.AutoScroll = true;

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

        if (pal_Content.Height > picBox.Height)
        {
            this.Height = this.Height - (pal_Content.Height - picBox.Height);
        }
        if (pal_Content.Width > picBox.Width)
        {
            this.Width = this.Width - (pal_Content.Width - picBox.Width);
        }
    }

    private static byte[] SaveToBytes(Image image)
    {
        using var ms = new MemoryStream();
        image.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        using var openFileDialog = new OpenFileDialog();
        openFileDialog.Filter = @"Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (openFileDialog.ShowDialog() != DialogResult.OK) return;

        var imagePath = openFileDialog.FileName;
        var bytes = File.ReadAllBytes(imagePath);
        ShowImage(bytes);
    }

    private void btn_Ok_Click(object sender, EventArgs e)
    {
        this.DialogResult = DialogResult.OK;
        this.Close();
    }
}