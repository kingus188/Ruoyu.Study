using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Minio;
using Minio.DataModel.Args;

namespace Ruoyu.Study.Student.Components.Oss;

public enum OssBucket
{
    Uploads,
}

public interface IOssService
{
    Task<string> UploadAsync(Stream stream, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null);
    Task<string> UploadAsync(byte[] data, string fileName, string contentType, OssBucket bucket = OssBucket.Uploads, string? folder = null);
    Task<Stream> DownloadAsync(string objectPath);
    Task CopyObjectAsync(string sourcePath, string destPath);
    Task<bool> DeleteAsync(string objectPath);
    Task<int> DeleteManyAsync(IEnumerable<string> objectPaths);
    Task<bool> CheckConnectivityAsync();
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
            OssBucket.Uploads => "uploads",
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
