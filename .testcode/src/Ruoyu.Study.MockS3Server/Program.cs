using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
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

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/", (HttpContext ctx) =>
{
    var response = new
    {
        server = "MockS3Server",
        version = "1.0.0",
        buckets = storage.ListBuckets().Count
    };
    ctx.Response.ContentType = "application/json";
    return ctx.Response.WriteAsync(JsonSerializer.Serialize(response));
});

app.MapPut("/{bucket}", (string bucket) =>
{
    storage.CreateBucket(bucket);
    return Results.Ok();
});

app.MapMethods("/{bucket}", new[] { "HEAD" }, (string bucket) =>
{
    return storage.BucketExists(bucket) ? Results.Ok() : Results.NotFound();
});

app.MapDelete("/{bucket}", (string bucket) =>
{
    if (!storage.BucketExists(bucket)) return Results.NotFound();
    storage.DeleteBucket(bucket);
    return Results.NoContent();
});

app.MapGet("/presign", (string? uploadKey, string? contentType, int? expireSeconds) =>
{
    var key = uploadKey ?? $"uploads/{Guid.NewGuid():N}.png";
    var expires = DateTimeOffset.UtcNow.AddSeconds(expireSeconds is > 0 ? expireSeconds.Value : 3600).ToUnixTimeSeconds();

    var response = new
    {
        uploadUrl = $"http://localhost:8333/ruoyu-study/{key}",
        url = $"http://localhost:8333/ruoyu-study/{key}",
        key = key,
        objectKey = key,
        bucket = "ruoyu-study",
        expires = expires,
        uploadFields = new Dictionary<string, string>()
    };

    var json = JsonSerializer.Serialize(response);
    return Results.Text(json, "application/json", Encoding.UTF8);
});

app.MapGet("/{bucket}", (string bucket, string? prefix, string? delimiter, string? maxKeys, string? encodingType, string? listType) =>
{
    var objects = storage.ListObjects(bucket, prefix ?? "");
    var delimiterStr = delimiter ?? "";
    var maxKeysInt = int.TryParse(maxKeys, out var mk) ? mk : 1000;

    var commonPrefixes = new HashSet<string>();
    var filteredObjects = new List<S3Object>();

    foreach (var obj in objects)
    {
        var relativeKey = obj.Key;
        if (!string.IsNullOrEmpty(prefix))
            relativeKey = obj.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? obj.Key[prefix.Length..]
                : null;

        if (relativeKey == null) continue;

        if (!string.IsNullOrEmpty(delimiter))
        {
            var delimIdx = relativeKey.IndexOf(delimiter);
            if (delimIdx >= 0)
            {
                var commonPrefix = prefix + relativeKey[..delimIdx] + delimiter;
                commonPrefixes.Add(commonPrefix);
                continue;
            }
        }

        filteredObjects.Add(obj);
    }

    var truncated = filteredObjects.Count > maxKeysInt;
    var results = filteredObjects.Take(maxKeysInt).ToList();

    var xmlns = "http://s3.amazonaws.com/doc/2006-03-01/";
    var ns = XNamespace.Get(xmlns);
    var xRoot = new XElement(ns + "ListBucketResult",
        new XElement(ns + "Name", bucket),
        new XElement(ns + "Prefix", prefix ?? ""),
        new XElement(ns + "Marker", ""),
        new XElement(ns + "MaxKeys", maxKeysInt.ToString()),
        new XElement(ns + "IsTruncated", truncated ? "true" : "false")
    );

    foreach (var o in results)
    {
        var contentsElement = new XElement(ns + "Contents",
            new XElement(ns + "Key", o.Key),
            new XElement(ns + "LastModified", o.LastModified.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
            new XElement(ns + "ETag", $"\"{o.ETag}\""),
            new XElement(ns + "Size", o.Size.ToString()),
            new XElement(ns + "StorageClass", "STANDARD")
        );

        if (!string.IsNullOrEmpty(o.OwnerId))
        {
            contentsElement.Add(new XElement(ns + "Owner",
                new XElement(ns + "ID", o.OwnerId),
                new XElement(ns + "DisplayName", o.OwnerDisplayName ?? o.OwnerId)));
        }

        xRoot.Add(contentsElement);
    }

    if (commonPrefixes.Count > 0)
    {
        xRoot.Add(commonPrefixes.Select(cp => new XElement(ns + "CommonPrefixes", new XElement(ns + "Prefix", cp))));
    }

    return Results.Text(xRoot.ToString(SaveOptions.DisableFormatting), "application/xml", Encoding.UTF8);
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
        var copyNs = XNamespace.Get("http://s3.amazonaws.com/doc/2006-03-01/");
        var xResp = new XElement(copyNs + "CopyObjectResult",
            new XElement(copyNs + "LastModified", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
            new XElement(copyNs + "ETag", $"\"{Guid.NewGuid():N}\"")
        );
        return Results.Text(xResp.ToString(), "application/xml", Encoding.UTF8);
    }

    var contentType = ctx.Request.ContentType ?? "application/octet-stream";
    using var ms = new MemoryStream();
    await ctx.Request.Body.CopyToAsync(ms);
    storage.PutObject(bucket, key, ms.ToArray(), contentType);

    ctx.Response.Headers["ETag"] = $"\"{Guid.NewGuid():N}\"";
    return Results.Ok();
});

app.MapGet("/{bucket}/{**key}", (string bucket, string key, HttpContext ctx) =>
{
    var data = storage.GetObject(bucket, key);
    if (data == null) return Results.NotFound();

    ctx.Response.ContentType = data.ContentType;
    ctx.Response.Headers["Content-Length"] = data.Size.ToString();
    ctx.Response.Headers["ETag"] = $"\"{data.ETag}\"";
    ctx.Response.Headers["Last-Modified"] = data.LastModified.ToString("R");

    return Results.Bytes(data.Data, data.ContentType);
});

app.MapMethods("/{bucket}/{**key}", new[] { "HEAD" }, (string bucket, string key, HttpContext ctx) =>
{
    var meta = storage.HeadObject(bucket, key);
    if (meta == null) return Results.NotFound();
    ctx.Response.Headers["Content-Length"] = meta.Size.ToString();
    ctx.Response.ContentType = meta.ContentType;
    ctx.Response.Headers["ETag"] = $"\"{meta.ETag}\"";
    ctx.Response.Headers["Last-Modified"] = meta.LastModified.ToString("R");
    return Results.Ok();
});

app.MapDelete("/{bucket}/{**key}", (string bucket, string key) =>
{
    storage.DeleteObject(bucket, key);
    return Results.NoContent();
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("MockS3Server started on http://0.0.0.0:{Port}", port);
    logger.LogInformation("Data root: {Root}", Path.GetFullPath(dataRoot));
    storage.CreateBucket("ruoyu-study");
    logger.LogInformation("Default bucket 'ruoyu-study' ready");
});

app.Run();

public class S3Object
{
    public string Key { get; set; } = "";
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "application/octet-stream";
    public DateTime LastModified { get; set; } = DateTime.UtcNow;
    public string ETag { get; set; } = "";

    public long Size => Data.LongLength;
    public string OwnerId { get; set; } = "";
    public string OwnerDisplayName { get; set; } = "";

    public Dictionary<string, string> Metadata { get; set; } = new();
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

    public void DeleteBucket(string bucket)
    {
        _buckets.TryRemove(bucket, out _);
        var bucketPath = Path.Combine(_dataRoot, bucket);
        if (Directory.Exists(bucketPath))
        {
            Directory.Delete(bucketPath, recursive: true);
        }
        _logger.LogInformation("Bucket deleted: {Bucket}", bucket);
    }

    public List<string> ListBuckets()
    {
        return _buckets.Keys.ToList();
    }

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
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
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