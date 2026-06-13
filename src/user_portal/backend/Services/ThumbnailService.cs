using Microsoft.Extensions.Caching.Memory;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace WebApi.Services;

public enum ImageSize
{
    Small,
    Thumbnail,
    Medium,
    Full,
}

public class ThumbnailService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<ThumbnailService> _logger;

    private static readonly Dictionary<ImageSize, int> SizeMap = new()
    {
        [ImageSize.Small] = 100,
        [ImageSize.Thumbnail] = 200,
        [ImageSize.Medium] = 800,
        [ImageSize.Full] = 0,
    };

    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(2);

    public ThumbnailService(IMemoryCache cache, ILogger<ThumbnailService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<(byte[] Data, string ContentType)> GenerateThumbnailAsync(
        Stream sourceStream, string objectPath, ImageSize size)
    {
        if (size == ImageSize.Full)
        {
            using var ms = new MemoryStream();
            await sourceStream.CopyToAsync(ms);
            return (ms.ToArray(), GetContentType(objectPath));
        }

        var cacheKey = $"thumb:{objectPath}:{size}";
        if (_cache.TryGetValue(cacheKey, out (byte[] Data, string ContentType) cached))
        {
            return cached;
        }

        var targetWidth = SizeMap[size];

        using var bufferMs = new MemoryStream();
        await sourceStream.CopyToAsync(bufferMs);
        var imageData = bufferMs.ToArray();

        _logger.LogInformation("ThumbnailService 缓冲完成, Path: {Path}, DataSize: {DataSize}, Header: {Header}",
            objectPath, imageData.Length,
            imageData.Length >= 8 ? Convert.ToHexString(imageData[..8]) : Convert.ToHexString(imageData));

        using var image = await Image.LoadAsync(new MemoryStream(imageData));

        if (image.Width <= targetWidth)
        {
            var result = (imageData, GetContentType(objectPath));
            _cache.Set(cacheKey, result, new MemoryCacheEntryOptions
            {
                SlidingExpiration = CacheDuration,
            });
            return result;
        }

        var ratio = (double)targetWidth / image.Width;
        var targetHeight = (int)(image.Height * ratio);

        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(targetWidth, targetHeight),
            Mode = ResizeMode.Max,
            Sampler = KnownResamplers.Lanczos3,
        }));

        using var outputMs = new MemoryStream();
        var encoder = new JpegEncoder { Quality = size == ImageSize.Small ? 70 : size == ImageSize.Thumbnail ? 75 : 85 };
        await image.SaveAsJpegAsync(outputMs, encoder);

        var thumbnailResult = (outputMs.ToArray(), "image/jpeg");
        _cache.Set(cacheKey, thumbnailResult, new MemoryCacheEntryOptions
        {
            SlidingExpiration = CacheDuration,
        });

        _logger.LogInformation("Generated thumbnail: {Path} → {Size} ({Width}x{Height})",
            objectPath, size, targetWidth, targetHeight);

        return thumbnailResult;
    }

    private static string GetContentType(string objectPath)
    {
        var ext = Path.GetExtension(objectPath).ToLowerInvariant();
        return ext switch
        {
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };
    }
}
