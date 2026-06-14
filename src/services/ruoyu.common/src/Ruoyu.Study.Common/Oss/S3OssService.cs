using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Minio;
using Minio.DataModel.Args;

namespace Ruoyu.Study.Common.Oss;

public enum OssBucket
{
    Uploads,      // uploads/
    Mistakes,     // mistakes/
    Questions,    // questions/
    Documents,    // documents/
    Vocabulary,   // vocabulary/
}

public interface IOssService
{
    Task<string> UploadAsync(Stream stream, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null);
    Task<string> UploadAsync(byte[] data, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null);
    Task<List<string>> UploadManyAsync(IEnumerable<(Stream stream, string fileName, string contentType)> files, OssBucket bucket = OssBucket.Uploads, string? folder = null);
    Task<Stream> DownloadAsync(string objectPath);
    Task<List<Stream>> DownloadManyAsync(IEnumerable<string> objectPaths);
    Task CopyObjectAsync(string sourcePath, string destPath);
    Task<bool> ObjectExistsAsync(string objectPath);
    Task<bool> DeleteAsync(string objectPath);
    Task<int> DeleteManyAsync(IEnumerable<string> objectPaths);
    Task<string> GetPresignedUrlAsync(string objectPath, int expirySeconds = 3600);
    Task<List<string>> GetPresignedUrlsAsync(IEnumerable<string> objectPaths, int expirySeconds = 3600);
    Task<bool> CheckConnectivityAsync();
    Task<List<OssObjectInfo>> ListObjectsAsync(string? prefix = null);
    Task<List<OssObjectInfo>> ListObjectsWithBucketAsync(OssBucket bucket, string? prefix = null);
}

public class OssObjectInfo
{
    public string ObjectPath { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTimeOffset? LastModified { get; set; }
    public bool IsZombie { get; set; }
}

public class S3OssService : IOssService
{
    private readonly IMinioClient _s3Client;
    private readonly string _bucketName;
    private readonly PathPrefixValidator? _prefixValidator;
    private readonly string? _publicEndpoint;

    public S3OssService(string endpoint, string accessKey, string secretKey, string bucketName, string[]? allowedPrefixes = null, string? publicEndpoint = null)
    {
        _bucketName = bucketName;
        _prefixValidator = allowedPrefixes != null ? new PathPrefixValidator(allowedPrefixes) : null;
        _publicEndpoint = publicEndpoint;

        _s3Client = new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(accessKey, secretKey)
            .WithSSL(false)
            .Build();
    }

    public async Task<string> UploadAsync(Stream stream, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null)
    {
        var objectPath = GenerateObjectPath(fileName, bucket, folder);
        _prefixValidator?.ValidateWritePath(objectPath);

        await EnsureBucketExistsAsync();

        var putObjectArgs = new PutObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectPath)
            .WithStreamData(stream)
            .WithObjectSize(stream.Length)
            .WithContentType(contentType);

        await _s3Client.PutObjectAsync(putObjectArgs);

        return objectPath;
    }

    public async Task<string> UploadAsync(byte[] data, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null)
    {
        using var stream = new MemoryStream(data);
        return await UploadAsync(stream, fileName, contentType, bucket, folder);
    }

    public async Task<List<string>> UploadManyAsync(IEnumerable<(Stream stream, string fileName, string contentType)> files, OssBucket bucket = OssBucket.Uploads, string? folder = null)
    {
        await EnsureBucketExistsAsync();

        var paths = new List<string>();
        var index = 0;

        foreach (var (stream, fileName, contentType) in files)
        {
            var objectPath = GenerateObjectPath($"{index}_{fileName}", bucket, folder);
            _prefixValidator?.ValidateWritePath(objectPath);

            var putObjectArgs = new PutObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectPath)
                .WithStreamData(stream)
                .WithObjectSize(stream.Length)
                .WithContentType(contentType);

            await _s3Client.PutObjectAsync(putObjectArgs);
            paths.Add(objectPath);
            index++;
        }

        return paths;
    }

    public async Task<Stream> DownloadAsync(string objectPath)
    {
        var memoryStream = new MemoryStream();

        var getObjectArgs = new GetObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectPath)
            .WithCallbackStream(stream =>
            {
                stream.CopyTo(memoryStream);
                memoryStream.Position = 0;
            });

        await _s3Client.GetObjectAsync(getObjectArgs);

        return memoryStream;
    }

    public async Task<List<Stream>> DownloadManyAsync(IEnumerable<string> objectPaths)
    {
        var streams = new List<Stream>();
        foreach (var path in objectPaths)
        {
            streams.Add(await DownloadAsync(path));
        }
        return streams;
    }

    public async Task CopyObjectAsync(string sourcePath, string destPath)
    {
        _prefixValidator?.ValidateWritePath(destPath);
        using var stream = await DownloadAsync(sourcePath);
        await EnsureBucketExistsAsync();

        var putObjectArgs = new PutObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(destPath)
            .WithStreamData(stream)
            .WithObjectSize(stream.Length)
            .WithContentType("image/jpeg");

        await _s3Client.PutObjectAsync(putObjectArgs);
    }

    public async Task<bool> ObjectExistsAsync(string objectPath)
    {
        try
        {
            var statArgs = new StatObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectPath);

            var stat = await _s3Client.StatObjectAsync(statArgs);
            return stat != null && stat.Size > 0;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> DeleteAsync(string objectPath)
    {
        try
        {
            _prefixValidator?.ValidateWritePath(objectPath);

            // 如果不是缩略图路径，先删除关联缩略图
            if (!ThumbnailHelper.IsThumbnailPath(objectPath))
            {
                var thumbnailPaths = ThumbnailHelper.GetAllThumbnailPaths(objectPath);
                foreach (var thumbPath in thumbnailPaths)
                {
                    try
                    {
                        var removeThumbArgs = new RemoveObjectArgs()
                            .WithBucket(_bucketName)
                            .WithObject(thumbPath);
                        await _s3Client.RemoveObjectAsync(removeThumbArgs);
                    }
                    catch
                    {
                        // 缩略图不存在时忽略
                    }
                }
            }

            var removeObjectArgs = new RemoveObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectPath);

            await _s3Client.RemoveObjectAsync(removeObjectArgs);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<int> DeleteManyAsync(IEnumerable<string> objectPaths)
    {
        var count = 0;
        foreach (var path in objectPaths)
        {
            if (await DeleteAsync(path))
            {
                count++;
            }
        }
        return count;
    }

    public async Task<string> GetPresignedUrlAsync(string objectPath, int expirySeconds = 3600)
    {
        var presignedGetObjectArgs = new PresignedGetObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectPath)
            .WithExpiry(expirySeconds);

        var url = await _s3Client.PresignedGetObjectAsync(presignedGetObjectArgs);

        // 如果配置了 PublicEndpoint，替换内部 URL 的 scheme+host 为公开端点 + /oss 路径
        if (!string.IsNullOrEmpty(_publicEndpoint) && !string.IsNullOrEmpty(url))
        {
            url = ReplaceHostWithPublicEndpoint(url);
        }

        return url;
    }

    public async Task<List<string>> GetPresignedUrlsAsync(IEnumerable<string> objectPaths, int expirySeconds = 3600)
    {
        var urls = new List<string>();
        foreach (var p in objectPaths)
        {
            urls.Add(await GetPresignedUrlAsync(p, expirySeconds));
        }
        return urls;
    }

    public async Task<bool> CheckConnectivityAsync()
    {
        try
        {
            var beArgs = new BucketExistsArgs().WithBucket(_bucketName);
            return await _s3Client.BucketExistsAsync(beArgs);
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<OssObjectInfo>> ListObjectsAsync(string? prefix = null)
    {
        var objects = new List<OssObjectInfo>();

        try
        {
            var listArgs = new ListObjectsArgs()
                .WithBucket(_bucketName)
                .WithPrefix(prefix)
                .WithRecursive(true);

            var observable = _s3Client.ListObjectsAsync(listArgs);
            var items = await observable.ToList();

            foreach (var item in items)
            {
                objects.Add(new OssObjectInfo
                {
                    ObjectPath = item.Key,
                    Size = (long)item.Size,
                    LastModified = string.IsNullOrEmpty(item.LastModified) ? null : DateTimeOffset.TryParse(item.LastModified, out var dt) ? (DateTimeOffset?)dt : null,
                    IsZombie = false
                });
            }
        }
        catch
        {
            // 忽略错误，返回空列表
        }

        return objects;
    }

    public async Task<List<OssObjectInfo>> ListObjectsWithBucketAsync(OssBucket bucket, string? prefix = null)
    {
        var bucketPrefix = bucket switch
        {
            OssBucket.Uploads => "uploads",
            OssBucket.Mistakes => "mistakes",
            OssBucket.Questions => "questions",
            OssBucket.Documents => "documents",
            OssBucket.Vocabulary => "vocabulary",
            _ => "others"
        };

        var fullPrefix = string.IsNullOrWhiteSpace(prefix)
            ? bucketPrefix
            : $"{bucketPrefix}/{prefix}";

        return await ListObjectsAsync(fullPrefix);
    }

    private async Task EnsureBucketExistsAsync()
    {
        var beArgs = new BucketExistsArgs().WithBucket(_bucketName);
        if (!await _s3Client.BucketExistsAsync(beArgs))
        {
            var mbArgs = new MakeBucketArgs().WithBucket(_bucketName);
            await _s3Client.MakeBucketAsync(mbArgs);
        }
    }

    /// <summary>
    /// 将内部 S3 URL 的 scheme+host 替换为 PublicEndpoint + /oss 路径前缀。
    /// 保留原始 path 和 query string（签名参数）。
    /// 示例：http://ruoyu-seaweedfs:8333/ruoyu-study/uploads/...?X-Amz-Algorithm=...
    ///   → https://ry.zhoufan.asia/oss/ruoyu-study/uploads/...?X-Amz-Algorithm=...
    /// </summary>
    private string ReplaceHostWithPublicEndpoint(string url)
    {
        try
        {
            var uri = new Uri(url);
            var publicUri = new Uri(_publicEndpoint!.TrimEnd('/'));
            // 构建新 URL：PublicEndpoint + /oss + 原始 path + query
            var newPath = "/oss" + uri.AbsolutePath;
            var newUrl = $"{publicUri.Scheme}://{publicUri.Authority}{newPath}{uri.Query}";
            return newUrl;
        }
        catch
        {
            // URL 解析失败时返回原始 URL
            return url;
        }
    }

    private static string GenerateObjectPath(string fileName, OssBucket bucket, string? folder = null)
    {
        var prefix = bucket switch
        {
            OssBucket.Uploads => "uploads",
            OssBucket.Mistakes => "mistakes",
            OssBucket.Questions => "questions",
            OssBucket.Documents => "documents",
            OssBucket.Vocabulary => "vocabulary",
            _ => "others"
        };

        if (!string.IsNullOrWhiteSpace(folder))
        {
            return $"{prefix}/{folder}/{fileName}";
        }

        var now = DateTime.UtcNow;
        return $"{prefix}/{now.Year}/{now.Month:D2}/{now.Day:D2}/{Guid.NewGuid():N}/{fileName}";
    }
}

public class OssOptions
{
    public string Endpoint { get; set; } = "localhost:8333";
    public string AccessKey { get; set; } = "seaweedfs_admin";
    public string SecretKey { get; set; } = "seaweedfs_admin";
    public string BucketName { get; set; } = "ruoyu-study";
    public bool IsSecure { get; set; } = false;
    /// <summary>公开访问端点，用于替换 presigned URL 的内部主机地址。格式：https://ry.zhoufan.asia</summary>
    public string? PublicEndpoint { get; set; }
}
