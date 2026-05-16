using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Minio;
using Minio.DataModel.Args;

namespace Ruoyu.Study.Common.Oss;

public enum OssBucket
{
    Mistakes,
    Uploads,
    Questions,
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
    Task<List<OssObjectInfo>> ListObjectsAsync(string? prefix = null, int page = 1, int pageSize = 1000);
    Task<List<OssObjectInfo>> ListObjectsWithBucketAsync(OssBucket bucket, string? prefix = null, int page = 1, int pageSize = 1000);
    Task<long> GetObjectCountAsync(OssBucket bucket);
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

    public S3OssService(string endpoint, string accessKey, string secretKey, string bucketName)
    {
        _bucketName = bucketName;

        _s3Client = new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(accessKey, secretKey)
            .Build();
    }

    public async Task<string> UploadAsync(Stream stream, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null)
    {
        var objectPath = GenerateObjectPath(fileName, bucket, folder);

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

        return await _s3Client.PresignedGetObjectAsync(presignedGetObjectArgs);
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

    public async Task<List<OssObjectInfo>> ListObjectsAsync(string? prefix = null, int page = 1, int pageSize = 1000)
    {
        var objects = new List<OssObjectInfo>();
        
        try
        {
            var listArgs = new ListObjectsArgs()
                .WithBucket(_bucketName)
                .WithPrefix(prefix)
                .WithRecursive(true)
                .WithMaxKeys(pageSize);

            int currentPage = 1;
            string? continuationToken = null;

            while (currentPage <= page)
            {
                if (continuationToken != null)
                {
                    listArgs = new ListObjectsArgs()
                        .WithBucket(_bucketName)
                        .WithPrefix(prefix)
                        .WithRecursive(true)
                        .WithMaxKeys(pageSize)
                        .WithContinuationToken(continuationToken);
                }

                var result = await _s3Client.ListObjectsAsync(listArgs);
                
                foreach (var item in result.Objects)
                {
                    if (currentPage == page)
                    {
                        objects.Add(new OssObjectInfo
                        {
                            ObjectPath = item.Key,
                            Size = item.Size,
                            LastModified = item.LastModified,
                            IsZombie = false
                        });
                    }
                }

                continuationToken = result.NextContinuationToken;
                
                if (string.IsNullOrEmpty(continuationToken))
                {
                    break;
                }

                currentPage++;
            }
        }
        catch
        {
            // 忽略错误，返回空列表
        }

        return objects;
    }

    public async Task<List<OssObjectInfo>> ListObjectsWithBucketAsync(OssBucket bucket, string? prefix = null, int page = 1, int pageSize = 1000)
    {
        var bucketPrefix = bucket switch
        {
            OssBucket.Mistakes => "mistakes",
            OssBucket.Uploads => "uploads",
            OssBucket.Questions => "questions",
            _ => "others"
        };

        var fullPrefix = string.IsNullOrWhiteSpace(prefix) 
            ? bucketPrefix 
            : $"{bucketPrefix}/{prefix}";

        return await ListObjectsAsync(fullPrefix, page, pageSize);
    }

    public async Task<long> GetObjectCountAsync(OssBucket bucket)
    {
        try
        {
            var fullPrefix = bucket switch
            {
                OssBucket.Mistakes => "mistakes",
                OssBucket.Uploads => "uploads",
                OssBucket.Questions => "questions",
                _ => "others"
            };

            var listArgs = new ListObjectsArgs()
                .WithBucket(_bucketName)
                .WithPrefix(fullPrefix)
                .WithRecursive(true);

            long totalCount = 0;
            string? continuationToken = null;

            do
            {
                if (continuationToken != null)
                {
                    listArgs = new ListObjectsArgs()
                        .WithBucket(_bucketName)
                        .WithPrefix(fullPrefix)
                        .WithRecursive(true)
                        .WithContinuationToken(continuationToken);
                }

                var result = await _s3Client.ListObjectsAsync(listArgs);
                totalCount += result.Objects.Count;
                continuationToken = result.NextContinuationToken;

            } while (!string.IsNullOrEmpty(continuationToken));

            return totalCount;
        }
        catch
        {
            return 0;
        }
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

    private static string GenerateObjectPath(string fileName, OssBucket bucket, string? folder = null)
    {
        var prefix = bucket switch
        {
            OssBucket.Mistakes => "mistakes",
            OssBucket.Uploads => "uploads",
            OssBucket.Questions => "questions",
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
}
