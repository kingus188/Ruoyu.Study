using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddConsole();

var port = builder.Configuration.GetValue<int>("Port", 8333);
var dataRoot = builder.Configuration["DataRoot"] ?? "data/oss";

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(port);
});

var app = builder.Build();
var storage = new S3Storage(dataRoot, app.Logger);

app.MapMethods("/{bucket}", new[] { "PUT" }, (string bucket) =>
{
    storage.CreateBucket(bucket);
    return Results.Ok();
});

app.MapMethods("/{bucket}", new[] { "HEAD" }, (string bucket) =>
{
    return storage.BucketExists(bucket) ? Results.Ok() : Results.NotFound();
});

app.MapGet("/{bucket}", (string bucket, string? prefix, string? listType) =>
{
    var objects = storage.ListObjects(bucket, prefix ?? "");
    var xRoot = new XElement("ListBucketResult",
        new XElement("Name", bucket),
        new XElement("Prefix", prefix ?? ""),
        new XElement("KeyCount", objects.Count),
        new XElement("MaxKeys", 1000),
        new XElement("IsTruncated", "false"),
        objects.Select(o => new XElement("Contents",
            new XElement("Key", o.Key),
            new XElement("LastModified", o.LastModified.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
            new XElement("Size", o.Size),
            new XElement("ETag", $"\"{o.ETag}\""),
            new XElement("StorageClass", "STANDARD")
        ))
    );
    return Results.Text(xRoot.ToString(), "application/xml", Encoding.UTF8);
});

app.MapMethods("/{bucket}/{**key}", new[] { "PUT" }, async (string bucket, string key, HttpContext ctx) =>
{
    var copySource = ctx.Request.Headers["x-amz-copy-source"].FirstOrDefault();
    if (copySource != null)
    {
        var sourcePath = copySource.TrimStart('/');
        var slashIdx = sourcePath.IndexOf('/');
        if (slashIdx < 0) return Results.BadRequest();
        var srcBucket = sourcePath[..slashIdx];
        var srcKey = sourcePath[(slashIdx + 1)..];
        storage.CopyObject(srcBucket, srcKey, bucket, key);
        var xResp = new XElement("CopyObjectResult",
            new XElement("LastModified", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"))
        );
        return Results.Text(xResp.ToString(), "application/xml", Encoding.UTF8);
    }

    var contentType = ctx.Request.ContentType ?? "application/octet-stream";
    using var ms = new MemoryStream();
    await ctx.Request.Body.CopyToAsync(ms);
    storage.PutObject(bucket, key, ms.ToArray(), contentType);
    return Results.Ok();
});

app.MapGet("/{bucket}/{**key}", (string bucket, string key) =>
{
    var data = storage.GetObject(bucket, key);
    if (data == null) return Results.NotFound();
    return Results.Bytes(data.Data, data.ContentType);
});

app.MapMethods("/{bucket}/{**key}", new[] { "HEAD" }, (string bucket, string key, HttpContext ctx) =>
{
    var meta = storage.HeadObject(bucket, key);
    if (meta == null) return Results.NotFound();
    ctx.Response.Headers.ContentLength = meta.Size;
    ctx.Response.ContentType = meta.ContentType;
    return Results.Ok();
});

app.MapDelete("/{bucket}/{**key}", (string bucket, string key) =>
{
    storage.DeleteObject(bucket, key);
    return Results.NoContent();
});

app.Run();

public class S3Object
{
    public string Key { get; set; } = "";
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "application/octet-stream";
    public DateTime LastModified { get; set; } = DateTime.UtcNow;
    public string ETag { get; set; } = "";
    public long Size => Data.Length;
}

public class S3Bucket
{
    public string Name { get; set; } = "";
    public ConcurrentDictionary<string, S3Object> Objects { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public class S3Storage
{
    private readonly ConcurrentDictionary<string, S3Bucket> _buckets = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _dataRoot;
    private readonly ILogger _logger;

    public S3Storage(string dataRoot, ILogger logger)
    {
        _dataRoot = Path.GetFullPath(dataRoot);
        Directory.CreateDirectory(_dataRoot);
        _logger = logger;
        _logger.LogInformation("MockS3Server data root: {Root}", _dataRoot);
    }

    public void CreateBucket(string bucket)
    {
        _buckets.TryAdd(bucket, new S3Bucket { Name = bucket });
        Directory.CreateDirectory(Path.Combine(_dataRoot, bucket));
        _logger.LogInformation("Bucket created: {Bucket}", bucket);
    }

    public bool BucketExists(string bucket) => _buckets.ContainsKey(bucket);

    public void PutObject(string bucket, string key, byte[] data, string contentType)
    {
        var b = _buckets.GetOrAdd(bucket, name => new S3Bucket { Name = name });
        var obj = new S3Object
        {
            Key = key,
            Data = data,
            ContentType = contentType,
            LastModified = DateTime.UtcNow,
            ETag = Guid.NewGuid().ToString("N")[..32]
        };
        b.Objects[key] = obj;

        var filePath = Path.Combine(_dataRoot, bucket, key.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllBytes(filePath, data);

        _logger.LogDebug("PutObject: {Bucket}/{Key} ({Size} bytes)", bucket, key, data.Length);
    }

    public S3Object? GetObject(string bucket, string key)
    {
        if (!_buckets.TryGetValue(bucket, out var b)) return null;
        return b.Objects.TryGetValue(key, out var obj) ? obj : null;
    }

    public S3Object? HeadObject(string bucket, string key) => GetObject(bucket, key);

    public void DeleteObject(string bucket, string key)
    {
        if (!_buckets.TryGetValue(bucket, out var b)) return;
        b.Objects.TryRemove(key, out _);

        var filePath = Path.Combine(_dataRoot, bucket, key.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(filePath)) File.Delete(filePath);

        _logger.LogDebug("DeleteObject: {Bucket}/{Key}", bucket, key);
    }

    public void CopyObject(string srcBucket, string srcKey, string destBucket, string destKey)
    {
        var srcObj = GetObject(srcBucket, srcKey)
            ?? throw new FileNotFoundException($"Source object not found: {srcBucket}/{srcKey}");
        PutObject(destBucket, destKey, srcObj.Data, srcObj.ContentType);
        _logger.LogDebug("CopyObject: {SrcBucket}/{SrcKey} -> {DestBucket}/{DestKey}", srcBucket, srcKey, destBucket, destKey);
    }

    public List<S3Object> ListObjects(string bucket, string prefix)
    {
        if (!_buckets.TryGetValue(bucket, out var b)) return new List<S3Object>();
        return b.Objects.Values
            .Where(o => string.IsNullOrEmpty(prefix) || o.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(o => o.Key)
            .ToList();
    }
}
