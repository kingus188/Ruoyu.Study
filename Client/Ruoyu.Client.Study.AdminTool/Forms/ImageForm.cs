namespace Ruoyu.Client.Study.AdminTool.Forms;

public partial class ImageForm : Form
{
    public ImageForm()
    {
        InitializeComponent();
    }

    public void ShowImage(byte[] bytes)
    {
        MemoryStream ms = new MemoryStream();
        //图像数据由文件流写入内存流
        ms.Write(bytes, 0, bytes.Length);
        picBox.Image = Image.FromStream(ms);
    }
}