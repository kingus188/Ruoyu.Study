using Microsoft.Extensions.DependencyInjection;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Infrastructure.Study.Tools;
using Ruoyu.QrGenerator.Contract.Protos;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace TestWinform;

public partial class CombineImageForm : Form
{
    private readonly QrService.QrServiceClient _qrServiceClient;

    public CombineImageForm()
    {
        InitializeComponent();

        _qrServiceClient =
            Program.ServiceProvider?.GetService<IGrpcClientFactory>().Get<QrService.QrServiceClient>("qrgenerator")
                                  ?? throw new InvalidOperationException("gRPC client not found");
    }

    private void button1_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog();
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            var qr = _qrServiceClient.GenerateQr(new GenerateQrRequest
            {
                Data = "2412030fadfadfadf",
                Height = 100,
                Width = 100
            });
            var qrStr = qr.Bytes.ToBase64();

            var codeBytes = ImageTool.StringToImage("2412030fadfadfadf");
            var codeStr = ImageTool.ToBase64(codeBytes);

            var imageBytes = File.ReadAllBytes(dialog.FileName);

            var combine = ImageTool.CombineImagesToA4Proportional(qr.Bytes.ToByteArray(), codeBytes, imageBytes, 200);
            var basr64 = ImageTool.ToBase64(combine);

            using var ms = new MemoryStream(combine);
            var img = Image.FromStream(ms);
            pictureBox1.Image = img;
        }
    }
}