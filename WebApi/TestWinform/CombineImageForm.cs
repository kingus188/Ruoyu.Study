using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TestWinform
{
    public partial class CombineImageForm : Form
    {
        public CombineImageForm()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog();
            if(dialog.ShowDialog() == DialogResult.OK)
            {
                var qrBytes = QrCode.Generate("241203033808861", 100, 100);
                var qrStr = ImageTool.ToBase64(qrBytes);

                var codeBytes = ImageTool.StringToImage("241203033808861");
                var codeStr = ImageTool.ToBase64(codeBytes);

                var imageBytes = File.ReadAllBytes(dialog.FileName);

                var combine = ImageTool.CombineImagesToA4Proportional(qrBytes, codeBytes, imageBytes, 200);
                var basr64 = ImageTool.ToBase64(combine);

                using var ms = new MemoryStream(combine);
                var img = Image.FromStream(ms);
                pictureBox1.Image = img;
            }
        }
    }
}
