using SkiaSharp;
using System;
using System.IO;
using ZXing;
using ZXing.Common;
using ZXing.SkiaSharp;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class QrCode
{
    public static byte[] Create(string value)
    {
        using var qrCodeGenerator = new QRCoder.QRCodeGenerator();
        using var qrCodeData = qrCodeGenerator.CreateQrCode(value, QRCoder.QRCodeGenerator.ECCLevel.Q);
        var qrCode = new QRCoder.BitmapByteQRCode(qrCodeData);
        var bitmap = qrCode.GetGraphic(8);
        return bitmap;
    }

    public static byte[] Generate(string qrCodeData, int width = 100, int height = 100)
    {
        if (string.IsNullOrEmpty(qrCodeData))
            throw new ArgumentException("QR code data cannot be null or empty.", nameof(qrCodeData));

        var writer = new BarcodeWriter
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new EncodingOptions
            {
                Width = width,
                Height = height,
                Margin = 1
            },
            Renderer = new ZXing.SkiaSharp.Rendering.SKBitmapRenderer() // 使用 SkiaSharp 渲染器
        };

        using var bitmap = writer.Write(qrCodeData);
        using var ms = new MemoryStream();
        // 将 SKBitmap 转换为 PNG 格式的字节数组
        var imageInfo = new SKImageInfo(bitmap.Width, bitmap.Height);
        using (var surface = SKSurface.Create(imageInfo))
        {
            surface.Canvas.DrawBitmap(bitmap, 0, 0);
            var img = surface.Snapshot();
            using (var png = img.Encode(SKEncodedImageFormat.Png, 100)) // 设置PNG编码质量为最高
            {
                png.SaveTo(ms);
            }
        }
        return ms.ToArray();
    }
}