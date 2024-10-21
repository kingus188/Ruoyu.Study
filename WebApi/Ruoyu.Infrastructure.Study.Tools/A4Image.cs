using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.Collections.Generic;
using System.IO;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class A4Image
{
    // 以打印机300dpi设置的A4纸对应像素
    private const int Width = 2480;
    private const int Height = 3508;

    public static byte[] Create(IEnumerable<byte[]> images, int padding)
    {
        using var a4Image = new Image<Rgba32>(Width, Height);
        var y = padding;
        a4Image.Mutate(ctx =>
        {
            foreach (var bytes in images)
            {
                using var ms = new MemoryStream(bytes);
                using var inputImage = Image.Load<Rgba32>(ms);
                ctx.DrawImage(inputImage, new Point(padding, y), 1f);
                y += inputImage.Height;
            }
        });

        using var outputStream = new MemoryStream();
        a4Image.Save(outputStream, new JpegEncoder());
        return outputStream.ToArray();
    }
}