using Microsoft.Extensions.DependencyInjection;
using Qz.GrpcImage.Contract.Protos;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Infrastructure.Study.Tools;
using Ruoyu.QrGenerator.Contract.Protos;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TestWinform;

public partial class CombineImageForm : Form
{
    private readonly QrService.QrServiceClient _qrServiceClient;
    private readonly ImageService.ImageServiceClient _imageServiceClient;

    public CombineImageForm()
    {
        InitializeComponent();

        var factory = Program.ServiceProvider.GetService<IGrpcClientFactory>();
        _qrServiceClient = factory.Get<QrService.QrServiceClient>("qrgenerator");
        _imageServiceClient = factory.Get<ImageService.ImageServiceClient>("image");

    }

    private void button1_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog();
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            var qrImg = _qrServiceClient.GenerateQr(new GenerateQrRequest
            {
                Data = "2412030fadfadfadf",
                Height = 100,
                Width = 100
            });
            //var qrStr = qr.Bytes.ToBase64();

            var textImg = _imageServiceClient.FromText(
                new TextRequest
                {
                    Text = "2412030fadfadfadf",
                    FontSize = 24,
                    Offset = new Qz.GrpcImage.Contract.Protos.Point
                    {
                        X = 5,
                        Y = 5,
                    }
                });
            var codeStr = ImageTool.ToBase64(textImg.Value.ToArray());

            var imageBytes = File.ReadAllBytes(dialog.FileName);

            var layers = new List<Qz.GrpcImage.Contract.Protos.Layer>
            {
                new Layer { Image = qrImg.Bytes },
                new Layer { Image = textImg.Value, Offset = new Qz.GrpcImage.Contract.Protos.Point { X = 100 } },
                new Layer 
                { 
                    Image = Google.Protobuf.ByteString.FromBase64(ImageTool.ToBase64(imageBytes)), 
                    CanScale = true, 
                    Offset = new Qz.GrpcImage.Contract.Protos.Point { X = 100, Y = textImg.Height } 
                }
            };
            var combine = _imageServiceClient.Merge(new MergeRequest { Layers = { layers } });
            //var basr64 = ImageTool.ToBase64(combine);

            var compress = _imageServiceClient.Compress(
                new CompressRequest
                {
                    Image = combine.Value,
                    MaxSide = (uint)(combine.Width / 2)
                });

            var rotate = _imageServiceClient.Rotate(
                new RotateRequest
                {
                    Image = compress.Value,
                    Angle = 90,
                    Clockwise = true,
                });

            using var ms = new MemoryStream(rotate.Value.ToArray());
            var img = Image.FromStream(ms);
            pictureBox1.Image = img;
        }
    }
}