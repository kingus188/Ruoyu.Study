using Ruoyu.Infrastructure.Study.Tools;

namespace TestWinform
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void btn_Select_Click(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog();
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var filePath = dialog.FileName;
                var data = File.ReadAllBytes(filePath);

                var res1 = TextIn.HandWrittenErase(data);
                data = ImageTool.FromBase64(res1.Result.Image);
                var res2 = TextIn.Enhance(data);
                data = ImageTool.FromBase64(res2.Result.Images[0].Image);
                SetImage(data);
            }
        }

        private void btn_Call_Click(object sender, EventArgs e)
        {
            if (pictureBox1.Image != null)
            {
                using var ms = new MemoryStream();
                pictureBox1.Image.Save(ms, pictureBox1.Image.RawFormat);
                var bytes = ms.ToArray();

                var response = TextIn.HandWrittenErase(bytes);
                var data = ImageTool.FromBase64(response.Result.Image);
                SetImage(data);
            }
        }

        private void SetImage(byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            var image = Image.FromStream(ms);
            pictureBox1.Image = image;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            using var form = new CombineImageForm();
            form.ShowDialog();
        }
    }
}
