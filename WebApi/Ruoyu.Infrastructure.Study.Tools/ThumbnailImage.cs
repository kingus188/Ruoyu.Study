using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class ThumbnailImage
{
    public static async Task<string> GetBase64(Stream fileStream)
    {
        using var image = await Image.LoadAsync(fileStream);
        const int thumbnailWidth = 100;
        const int thumbnailHeight = 100;
        using var thumbnail = new MemoryStream();
        image.Mutate(x => x.Resize(thumbnailWidth, thumbnailHeight));
        await image.SaveAsPngAsync(thumbnail);

        // 转换为Base64字符串
        var thumbnailBase64 = Convert.ToBase64String(thumbnail.ToArray());
        return thumbnailBase64;
    }
}