using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using Ruoyu.Client.Study.AdminTool.Api;

namespace Ruoyu.Client.Study.AdminTool.Forms;

public partial class MistakeForm : Form
{
    private static string _studentId;

    public MistakeForm()
    {
        InitializeComponent();
    }

    internal void Init(string stuId)
    {
        _studentId = stuId;
    }

    internal void Init(MistakeDto mistakeDto)
    {
        this.btn_Add.Enabled = false;
        this.btn_Select.Enabled = false;

        var bytes = Convert.FromBase64String(mistakeDto.ImageData);
        using var ms = new MemoryStream(bytes);
        pic_Box.Image = Image.FromStream(ms);

    }

    private void btn_Select_Click(object sender, EventArgs e)
    {
        using var openFileDialog = new OpenFileDialog();
        openFileDialog.Filter = "Image Files (*.bmp;*.jpg;*.jpeg;*.png)|*.bmp;*.jpg;*.jpeg;*.png";
        if (openFileDialog.ShowDialog() == DialogResult.OK)
        {
            var imagePath = openFileDialog.FileName;
            // 加载图片
            var bitmap = new Bitmap(imagePath);
            pic_Box.Image = bitmap;
        }
    }

    private void btn_Add_Click(object sender, EventArgs e)
    {
        using var ms = new MemoryStream();
        pic_Box.Image.Save(ms, pic_Box.Image.RawFormat);
        var bytes = ms.ToArray();
        var data = Convert.ToBase64String(bytes);

        var mistakeDto = new AddMistakeDto
        {
            SubjectId = 1,
            Date = DateTime.Now,
            ImageData = data,
        };
        WebApiClient.Instance.QueryUnSync();
        WebApiClient.Instance.GetMistakeDetail();
        //WebApiClient.Instance.AddMistake(_studentId, mistakeDto);
        this.Close();
    }
}