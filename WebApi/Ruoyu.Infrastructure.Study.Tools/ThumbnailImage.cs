using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class ThumbnailImage
{
    private const int _05M = _1M / 2;
    private const int _1M = 1 * 1024 * 1024;
    private const int _2M = 2 * _1M;

    public static byte[] Compress05M360(byte[] imageData)
    {
        return Compress(imageData, _05M, 360);
    }

    public static byte[] Compress1M720(byte[] imageData)
    {
        return Compress(imageData, _2M, 720);
    }

    public static byte[] Compress2M1280(byte[] imageData)
    {
        return Compress(imageData, _2M, 1280);
    }

    private static byte[] Compress(byte[] imageData, 
        int targetSizeInBytes = 50 * 1024, // 50K
        int sizeLimitPx = 100)
    {
        if(imageData == null 
            || imageData.Length < 1)
        {
            return null;
        }

        // 检查是否需要按比例缩小图像
        using var image = Image.Load(imageData);
        if (image.Width > sizeLimitPx || image.Height > sizeLimitPx)
        {
            var ratio = Math.Min((float)sizeLimitPx / image.Width, (float)sizeLimitPx / image.Height);
            var newWidth = (int)(image.Width * ratio);
            var newHeight = (int)(image.Height * ratio);
            image.Mutate(ctx => ctx.Resize(newWidth, newHeight));
        }

        // 首先尝试以最高质量保存调整尺寸后的图像
        using var ms = new MemoryStream();
        var encoder = new JpegEncoder { Quality = 100 };
        image.Save(ms, encoder);
        if (ms.Length <= targetSizeInBytes)
        {
            return ms.ToArray();
        }

        // 如果不满足，尝试估算一个初始质量值
        var sizeRatio = (double)targetSizeInBytes / ms.Length;
        var estimatedQuality = (int)Math.Sqrt(sizeRatio) * 90;
        estimatedQuality = Math.Max(10, Math.Min(estimatedQuality, 100));

        // 逐级降低质量确保满足文件大小要求
        while (ms.Length > targetSizeInBytes && encoder.Quality > 10)
        {
            ms.SetLength(0);
            encoder = new JpegEncoder { Quality = estimatedQuality };
            image.Save(ms, encoder);
            
            // 下次降低5个点质量
            estimatedQuality -= 5;
        }

        // 返回最终压缩后的图像数据
        return ms.ToArray();
    }

    public static string GetBase64(Stream fileStream)
    {
        using var image = Image.Load(fileStream);
        const int thumbnailWidth = 100;
        const int thumbnailHeight = 100;
        using var thumbnail = new MemoryStream();
        image.Mutate(x => x.Resize(thumbnailWidth, thumbnailHeight));
        image.SaveAsPng(thumbnail);
        // 转换为Base64字符串
        var thumbnailBase64 = Convert.ToBase64String(thumbnail.ToArray());
        return thumbnailBase64;
    }
}