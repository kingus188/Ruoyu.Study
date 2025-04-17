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

    public bool ButtonWrongVisible
    {
        get => this.btn_Wrong.Visible;
        set => this.btn_Wrong.Visible = value;
    }

    public string ButtonSelectText
    {
        get => this.btn_Select.Text;
        set => this.btn_Select.Text = value;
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

    public void HideAllButton()
    {
        this.btn_Ok.Visible = false;
        this.btn_Select.Visible = false;
        this.btn_Wrong.Visible = false;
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
            var height = this.Height - (pal_Content.Height - picBox.Height);
            this.Height = height < 220 ? 220 : height;
        }
        else
        {
            var height = this.Height + (picBox.Height - pal_Content.Height);
            this.Height = height > 960 ? 960 : height;
        }
        if (pal_Content.Width > picBox.Width)
        {
            var width = this.Width - (pal_Content.Width - picBox.Width);
            this.Width = width < 320 ? 320 : width;
        }
        else
        {
            var width = this.Width + (picBox.Width - pal_Content.Width);
            this.Width = width > 1280 ? 1280 : width;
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

    private void btn_Wrong_Click(object sender, EventArgs e)
    {
        using var form = new CommentsForm();
        form.Text = @"错误原因";
        form.DefaultValue = @"如果有必要，可以写下错误原因";
        form.ButtonOkText = @"提交";
        if(form.ShowDialog() == DialogResult.OK)
        {
            if(!string.IsNullOrEmpty(form.Value))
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