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
        return Convert.ToBase64String(imageData);
    }

    public static byte[] ToImageBytes(string text, 
        int width = 800, int height = 200, string fontFamily = "Arial", float fontSize = 48, float x = 10, float y = 10)
    {
        if (string.IsNullOrEmpty(text))
            throw new ArgumentException("Text cannot be null or empty.", nameof(text));
        
        // 创建字体
        var font = SystemFonts.CreateFont(fontFamily, fontSize);
        // 创建空白图像并填充背景色为白色
        using var image = new Image<Rgba32>(width, height, new Rgba32(255, 255, 255, 255));
        // 在图像上绘制文本，使用固定的x和y坐标
        image.Mutate(ctx => ctx.DrawText(text, font, Color.Black, new PointF(x, y)));
        // 将图像保存到内存流并转换为字节数组
        using var ms = new MemoryStream();
        image.Save(ms, new PngEncoder());
        return ms.ToArray();
    }
}