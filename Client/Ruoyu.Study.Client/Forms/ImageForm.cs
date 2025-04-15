using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Forms;

public partial class ImageForm : Form
{
    public ImageForm()
    {
        InitializeComponent();
    }

    public void ShowImage(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        ShowImage(bytes);
    }

    public void ShowImage(byte[] bytes)
    {
        if(picBox.Image != null)
        {
            picBox.Image.Dispose();
            picBox.Image = null;
        }

        using var ms = new MemoryStream();
        //图像数据由文件流写入内存流
        ms.Write(bytes, 0, bytes.Length);
        picBox.Image = Image.FromStream(ms);
    }
}