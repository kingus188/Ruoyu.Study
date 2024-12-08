using SkiaSharp;
using System;
using System.Collections.Generic;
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

    /// <summary>
    /// 扫描给定的图像字节数组中的第一个二维码，并返回其内容及位置。
    /// </summary>
    /// <param name="imageBytes">图像的字节数组。</param>
    /// <returns>包含二维码文本和位置点的对象，如果没有找到则为 null。</returns>
    public static (string content, ResultPoint[] points) ScanFirstQrCode(byte[] imageBytes)
    {
        using (var stream = new MemoryStream(imageBytes))
        {
            // 加载图片
            using (var bitmap = SKBitmap.Decode(stream))
            {
                if (bitmap == null)
                {
                    return (null, null); // 图像加载失败
                }

                var reader = new MultiFormatReader();
                var hints = new Dictionary<DecodeHintType, object>
                {
                    { DecodeHintType.TRY_HARDER, true },
                    { DecodeHintType.POSSIBLE_FORMATS, new[] { BarcodeFormat.QR_CODE } }
                };

                //// 创建 LuminanceSource 与 BinaryBitmap
                //var luminanceSource = new RGBLuminanceSource(bitmap.Bytes, bitmap.Width, bitmap.Height);
                //var binarizer = new HybridBinarizer(luminanceSource);
                //var binaryBitmap = new BinaryBitmap(binarizer);

                // 创建 LuminanceSource 与 BinaryBitmap
                byte[] grayScaleData = new byte[bitmap.Width * bitmap.Height];
                for (int y = 0; y < bitmap.Height; y++)
                {
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        SKColor color = bitmap.GetPixel(x, y);
                        byte gray = (byte)((color.Red * 30 + color.Green * 59 + color.Blue * 11) / 100);
                        grayScaleData[y * bitmap.Width + x] = gray;
                    }
                }

                var luminanceSource = new RGBLuminanceSource(grayScaleData, bitmap.Width, bitmap.Height);
                var binarizer = new GlobalHistogramBinarizer(luminanceSource); // 尝试使用不同的二值化方法
                var binaryBitmap = new BinaryBitmap(binarizer);

                try
                {
                    // 尝试解码整个图像
                    var result = reader.decode(binaryBitmap, hints);
                    if (result != null)
                    {
                        // 返回二维码的内容和位置点
                        return (result.Text, result.ResultPoints);
                    }
                }
                catch
                {
                    return (null, null);
                }
            }
        }

        // 如果没有找到二维码，则返回 null
        return (null, null);
    }
}

public class QrCodeInfo
{
    public string Value { get; set; }
}