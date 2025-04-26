using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class ImageTool
{
    public static byte[] FromBase64(string strBase64)
    {
        if (string.IsNullOrEmpty(strBase64))
        {
            return null;
        }

        const string flag = "base64,";
        byte[] imageData;
        if (strBase64.Contains(flag))
        {
            var indexBase64 = strBase64.IndexOf(flag, StringComparison.Ordinal);
            var imageStr = strBase64.Substring(indexBase64 + 7);
            imageData = Convert.FromBase64String(imageStr);
        }
        else
        {
            imageData = Convert.FromBase64String(strBase64);
        }

        return imageData;
    }

    public static string ToBase64(byte[] imageData)
    {
        if(imageData == null 
            || imageData.Length < 1)
        {
            return null;
        }

        return Convert.ToBase64String(imageData);
    }

    public static byte[] StringToImage(string text,
        int width = 210, int height = 40,
        string fontFamily = "Liberation Sans", float fontSize = 24,
        float x = 10, float y = 10)
    {
        if (string.IsNullOrEmpty(text))
            throw new ArgumentException("Text cannot be null or empty.", nameof(text));

        Font font;
        try
        {
            // 创建字体
            font = SystemFonts.CreateFont(fontFamily, fontSize);
        }
        catch
        {
            font = SystemFonts.CreateFont("Arial", fontSize);
        }

        // 创建空白图像并填充背景色为白色
        using var image = new Image<Rgba32>(width, height, new Rgba32(255, 255, 255, 255));
        // 在图像上绘制文本，使用固定的x和y坐标
        image.Mutate(ctx => ctx.DrawText(text, font, Color.Black, new PointF(x, y)));
        // 将图像保存到内存流并转换为字节数组
        using var ms = new MemoryStream();
        image.Save(ms, new PngEncoder());
        return ms.ToArray();
    }

    public static byte[] CombineImagesToA4Proportional(byte[] imageBytes1, byte[] imageBytes2, byte[] imageBytes3, 
        int dpi = 300)
    {
        // Define A4 width in pixels at 300 DPI.
        const float mmToInch = 1 / 25.4f;
        // A4 width in pixels
        var a4WidthPx = (int)(210 * mmToInch * dpi); 
        // Define margins in pixels (assuming 10mm margins all around).
        var marginPx = (int)(10 * mmToInch * dpi);

        // Load the images from byte arrays.
        using var image1 = Image.Load<Rgba32>(imageBytes1);
        using var image2 = Image.Load<Rgba32>(imageBytes2);
        using var image3 = Image.Load<Rgba32>(imageBytes3);

        // Calculate combined dimensions and scale factor for image3 if necessary.
        if ((image1.Width + image3.Width/* + marginPx * 2*/) > a4WidthPx)
        {
            var scaleFactor = (float)(a4WidthPx/* - marginPx * 2*/ - image1.Width) / image3.Width;
            var targetWidth = (int)(image3.Width * scaleFactor);
            var targetHeight = (int)(image3.Height * scaleFactor);
            image3.Mutate(ctx => ctx.Resize(targetWidth, targetHeight));
        }

        // Recalculate the combined width and height of the images with margins after scaling.
        var combinedHeight = marginPx + Math.Max(image1.Height, image2.Height + image3.Height);
        // Create a new blank image with the calculated size and white background.
        using var combinedImage = new Image<Rgba32>(a4WidthPx, combinedHeight, Color.White);

        var writeImage1 = image1;
        var writeImage2 = image2;
        var writeImage3 = image3;
        // Draw the images onto the combined image with specified positions including margins
        combinedImage.Mutate(ctx =>
        {
            ctx
            .DrawImage(writeImage1, new Point(x: 0, y: 0), 1f)
            .DrawImage(writeImage2, new Point(x: writeImage1.Width, y: 0), 1f)
            .DrawImage(writeImage3, new Point(x: writeImage1.Width, y: writeImage2.Height), 1f);
        });

        // Save the combined image to a byte array.
        using var ms = new MemoryStream();
        combinedImage.SaveAsPng(ms);
        return ms.ToArray();
    }

    public static byte[] Rotate(byte[] imageBytes, bool clockwise, float angle)
    {
        using var inputStream = new MemoryStream(imageBytes);
        using var image = Image.Load(inputStream);
        if (!clockwise)
        {
            angle = -angle;
        }
        image.Mutate(x => x.Rotate(angle));

        using var outputStream = new MemoryStream();
        image.Save(outputStream, new PngEncoder());
        return outputStream.ToArray();
    }
}