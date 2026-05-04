using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http.Features;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;
using WebApi.Services;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["IdentityService:GrpcUrl"] ?? "http://localhost:5001";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Identity gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
    });

    return new AuthGrpcService.AuthGrpcServiceClient(channel);
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["StudentService:GrpcUrl"] ?? "http://localhost:5005";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Student gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
        MaxSendMessageSize = 100 * 1024 * 1024,
        MaxReceiveMessageSize = 100 * 1024 * 1024,
    });

    return new StudentLearningGrpcService.StudentLearningGrpcServiceClient(channel);
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["StudentService:GrpcUrl"] ?? "http://localhost:5005";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Student Management gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
    });

    return new StudentManagementGrpcService.StudentManagementGrpcServiceClient(channel);
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["MistakeService:GrpcUrl"] ?? "http://localhost:5006";
    var logger = sp.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("Connecting to Mistake gRPC: {Url}", grpcUrl);

    var handler = new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(5),
        MaxConnectionsPerServer = 10,
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        EnableMultipleHttp2Connections = true,
    };

    var channel = GrpcChannel.ForAddress(grpcUrl, new GrpcChannelOptions
    {
        HttpHandler = handler,
        MaxRetryAttempts = 3,
        MaxSendMessageSize = 100 * 1024 * 1024,
        MaxReceiveMessageSize = 100 * 1024 * 1024,
    });

    return new MistakeGrpcService.MistakeGrpcServiceClient(channel);
});

builder.Services.AddSingleton<IOssService>(sp =>
{
    var ossOptions = builder.Configuration.GetSection("Oss").Get<OssOptions>() ?? new OssOptions();
    var ossLogger = sp.GetRequiredService<ILogger<Program>>();
    ossLogger.LogInformation("OSS 配置: Endpoint={Endpoint}, Bucket={Bucket}", ossOptions.Endpoint, ossOptions.BucketName);
    return new S3OssService(
        ossOptions.Endpoint,
        ossOptions.AccessKey,
        ossOptions.SecretKey,
        ossOptions.BucketName);
});

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ThumbnailService>();

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 20 * 1024 * 1024;
});

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 20 * 1024 * 1024;
});

var app = builder.Build();

app.UseCors();

app.MapPost("/api/auth/send-sms-code", (
    SmsSendCodeRequest request,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
    {
        return Results.BadRequest(new { success = false, message = "手机号格式不正确" });
    }

    logger.LogInformation("发送短信验证码请求, Phone: {Phone}", request.Phone);

    return Results.Ok(new { success = true, message = "验证码已发送" });
});

app.MapPost("/api/auth/sms-login", async (
    SmsLoginRequest request,
    AuthGrpcService.AuthGrpcServiceClient authClient,
    StudentManagementGrpcService.StudentManagementGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Code))
    {
        return Results.BadRequest(new LoginResponse
        {
            Success = false,
            Message = "手机号和验证码不能为空"
        });
    }

    try
    {
        var grpcRequest = new GetTokenRequest
        {
            GrantType = "sms",
            Sms = new SmsCredential
            {
                Phone = request.Phone,
                Code = request.Code
            }
        };

        var response = await authClient.GetTokenAsync(grpcRequest, cancellationToken: cancellationToken);

        if (!response.Success)
        {
            return Results.Ok(new LoginResponse
            {
                Success = false,
                Message = response.Message
            });
        }

        var loginResult = new LoginResponse
        {
            Success = true,
            Message = response.Message,
            AccessToken = response.AccessToken,
            RefreshToken = response.RefreshToken,
            ExpiresIn = response.ExpiresIn,
            ExpiresAt = response.ExpiresAt,
            UserInfo = response.UserInfo == null ? null : new WebApi.Models.UserInfo
            {
                UserId = response.UserInfo.UserId,
                Username = response.UserInfo.Username,
                AuthMethod = response.UserInfo.AuthMethod
            }
        };

        try
        {
            var userId = response.UserInfo?.UserId ?? string.Empty;
            var studentResponse = await studentClient.GetStudentsByIdentityAccountIdAsync(
                new GetStudentsByAccountIdRequest { AccountId = userId },
                cancellationToken: cancellationToken);

            if (studentResponse.Students.Count == 0)
            {
                loginResult.HasStudent = false;
                loginResult.Students = [];
            }
            else
            {
                loginResult.HasStudent = true;
                loginResult.Students = studentResponse.Students.Select(p => new StudentInfo
                {
                    Id = p.Id,
                    Name = p.Name,
                    Grade = (int)p.Grade,
                    GradeName = Mappings.GradeToName((int)p.Grade),
                    IsDefault = p.IsDefault
                }).ToList();
            }
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", response.UserInfo?.UserId ?? "unknown");
            loginResult.HasStudent = false;
            loginResult.Students = [];
        }

        return Results.Ok(loginResult);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "身份服务调用失败, Phone: {Phone}", request.Phone);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/auth/me", async (
    HttpContext httpContext,
    StudentManagementGrpcService.StudentManagementGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var authHeader = httpContext.Request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Unauthorized();
    }

    var token = authHeader["Bearer ".Length..].Trim();
    if (string.IsNullOrWhiteSpace(token))
    {
        return Results.Unauthorized();
    }

    try
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
        {
            return Results.Unauthorized();
        }

        var payload = parts[1];
        var padding = payload.Length % 4;
        if (padding > 0) payload += new string('=', 4 - padding);
        var jsonBytes = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/'));
        var claims = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);

        var userId = ExtractClaim(claims, "sub")
                     ?? ExtractClaim(claims, "userId")
                     ?? ExtractClaim(claims, "user_id")
                     ?? ExtractClaim(claims, "nameid")
                     ?? ExtractClaim(claims, "nameidentifier")
                     ?? ExtractClaim(claims, "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");

        if (string.IsNullOrWhiteSpace(userId))
        {
            logger.LogWarning("JWT 负载解析失败，无法提取 userId。负载中的 claims: {Claims}",
                claims != null ? string.Join(", ", claims.Keys) : "null");
            return Results.Unauthorized();
        }

        var username = ExtractClaim(claims, "username")
                       ?? ExtractClaim(claims, "name")
                       ?? string.Empty;

        var loginResult = new LoginResponse
        {
            Success = true,
            UserInfo = new WebApi.Models.UserInfo
            {
                UserId = userId,
                Username = username,
                AuthMethod = "Token"
            }
        };

        try
        {
            var studentResponse = await studentClient.GetStudentsByIdentityAccountIdAsync(
                new GetStudentsByAccountIdRequest { AccountId = userId },
                cancellationToken: cancellationToken);

            if (studentResponse.Students.Count == 0)
            {
                loginResult.HasStudent = false;
                loginResult.Students = [];
            }
            else
            {
                loginResult.HasStudent = true;
                loginResult.Students = studentResponse.Students.Select(p => new StudentInfo
                {
                    Id = p.Id,
                    Name = p.Name,
                    Grade = (int)p.Grade,
                    GradeName = Mappings.GradeToName((int)p.Grade),
                    IsDefault = p.IsDefault
                }).ToList();
            }
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", userId);
            loginResult.HasStudent = false;
            loginResult.Students = [];
        }

        return Results.Ok(loginResult);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Token 解析失败");
        return Results.Unauthorized();
    }
});

app.MapGet("/api/auth/check-teacher", async (
    HttpContext httpContext,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var authHeader = httpContext.Request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Unauthorized();
    }

    var token = authHeader["Bearer ".Length..].Trim();
    if (string.IsNullOrWhiteSpace(token))
    {
        return Results.Unauthorized();
    }

    try
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
        {
            return Results.Unauthorized();
        }

        var payload = parts[1];
        var padding = payload.Length % 4;
        if (padding > 0) payload += new string('=', 4 - padding);
        var jsonBytes = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/'));
        var claims = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);

        var userId = ExtractClaim(claims, "sub")
                     ?? ExtractClaim(claims, "userId")
                     ?? ExtractClaim(claims, "user_id")
                     ?? ExtractClaim(claims, "nameid")
                     ?? ExtractClaim(claims, "nameidentifier")
                     ?? ExtractClaim(claims, "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");

        var phone = ExtractClaim(claims, "phone")
                    ?? ExtractClaim(claims, "phone_number")
                    ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Results.Ok(new { isTeacher = false });
        }

        var teacherPortalUrl = configuration["TeacherPortal:Url"] ?? "http://localhost:5004";
        var adminApiKey = configuration["TeacherPortal:AdminApiKey"] ?? "";

        if (string.IsNullOrWhiteSpace(adminApiKey))
        {
            return Results.Ok(new { isTeacher = false });
        }

        using var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("X-Admin-Key", adminApiKey);
        httpClient.Timeout = TimeSpan.FromSeconds(3);

        var response = await httpClient.GetAsync(
            $"{teacherPortalUrl}/api/auth/check-teacher?userId={Uri.EscapeDataString(userId)}&phone={Uri.EscapeDataString(phone)}");

        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            return Results.Ok(new { isTeacher = result.GetProperty("isTeacher").GetBoolean() });
        }

        return Results.Ok(new { isTeacher = false });
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Check-teacher request failed");
        return Results.Ok(new { isTeacher = false });
    }
});

app.MapPost("/api/student/set-default", async (
    WebApi.Models.SetDefaultStudentRequest request,
    HttpContext httpContext,
    StudentManagementGrpcService.StudentManagementGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var authHeader = httpContext.Request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Unauthorized();
    }

    var token = authHeader["Bearer ".Length..].Trim();
    if (string.IsNullOrWhiteSpace(token))
    {
        return Results.Unauthorized();
    }

    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { success = false, message = "缺少学生ID" });
    }

    try
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
        {
            return Results.Unauthorized();
        }

        var payload = parts[1];
        var padding = payload.Length % 4;
        if (padding > 0) payload += new string('=', 4 - padding);
        var jsonBytes = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/'));
        var claims = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);

        var userId = ExtractClaim(claims, "sub")
                     ?? ExtractClaim(claims, "userId")
                     ?? ExtractClaim(claims, "user_id")
                     ?? ExtractClaim(claims, "nameid")
                     ?? ExtractClaim(claims, "nameidentifier")
                     ?? ExtractClaim(claims, "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Results.Unauthorized();
        }

        var grpcRequest = new Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest
        {
            StudentId = request.StudentId,
            IdentityAccountId = userId
        };

        var grpcResponse = await studentClient.SetDefaultStudentAsync(grpcRequest, cancellationToken: cancellationToken);

        return Results.Ok(new { success = grpcResponse.Success, message = grpcResponse.Success ? "设置成功" : grpcResponse.ErrorMessage });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "设置默认学生失败, StudentId: {StudentId}", request.StudentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Token 解析失败");
        return Results.Unauthorized();
    }
});

app.MapPost("/api/image/upload-part", async (
    HttpContext httpContext,
    IOssService ossService,
    ILogger<Program> logger) =>
{
    IFormCollection form;
    try
    {
        form = await httpContext.Request.ReadFormAsync();
    }
    catch (Exception ex) when (ex is InvalidDataException or IOException)
    {
        logger.LogWarning(ex, "上传片段读取失败");
        return Results.BadRequest(new { success = false, message = "图片数据读取失败" });
    }

    var file = form.Files.FirstOrDefault();
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { success = false, message = "缺少图片文件" });
    }

    if (file.Length > 15 * 1024 * 1024)
    {
        return Results.BadRequest(new { success = false, message = "单张图片不能超过15MB" });
    }

    var partId = Guid.NewGuid().ToString("N");
    var stagingPath = $"staging/{partId}/upload.jpg";

    try
    {
        using var stream = file.OpenReadStream();
        await ossService.UploadAsync(stream, "upload.jpg", file.ContentType ?? "image/jpeg", OssBucket.Mistakes, $"staging/{partId}");

        logger.LogDebug("Upload part saved to OSS: {PartId}, Size: {Size}", partId, file.Length);

        return Results.Ok(new { partId, ossPath = stagingPath, size = file.Length });
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "上传片段保存到OSS失败, PartId: {PartId}", partId);
        return Results.BadRequest(new { success = false, message = "图片保存失败，请重试" });
    }
}).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(20 * 1024 * 1024));

app.MapPost("/api/image/upload", async (
    ImageUploadCommitRequest request,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    IOssService ossService,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new ImageUploadResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    if (request.PartIds == null || request.PartIds.Count == 0)
    {
        return Results.BadRequest(new ImageUploadResponse
        {
            Success = false,
            Message = "请至少上传一张图片"
        });
    }

    var stagingPaths = new List<string>();

    try
    {
        foreach (var partId in request.PartIds)
        {
            if (!partId.All(c => char.IsLetterOrDigit(c)))
            {
                return Results.BadRequest(new ImageUploadResponse
                {
                    Success = false,
                    Message = "无效的上传片段标识"
                });
            }

            var stagingPath = $"mistakes/staging/{partId}/upload.jpg";
            stagingPaths.Add(stagingPath);
        }

        var grpcRequest = new UploadImagesByPathsRequest
        {
            StudentId = request.StudentId,
        };
        grpcRequest.StagingPaths.AddRange(stagingPaths);

        var grpcResponse = await studentClient.UploadImagesByPathsAsync(grpcRequest, cancellationToken: cancellationToken);

        var response = new ImageUploadResponse
        {
            Success = grpcResponse.Success,
            Message = grpcResponse.Success ? "上传成功" : "部分图片已存在于系统中",
            UploadRecordId = grpcResponse.Record?.Id ?? string.Empty,
            ImageCount = grpcResponse.Record?.ImagePaths.Count ?? 0
        };

        foreach (var dup in grpcResponse.Duplicates)
        {
            response.Duplicates.Add(new DuplicateImageInfoItem
            {
                ImageIndex = dup.ImageIndex,
                UploadRecordId = dup.UploadRecordId,
                CreatedAt = dup.CreatedAt
            });
        }

        return Results.Ok(response);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "图片上传服务调用失败, StudentId: {StudentId}, StatusCode: {StatusCode}, Detail: {Detail}",
            request.StudentId, ex.StatusCode, ex.Status.Detail);

        try { await ossService.DeleteManyAsync(stagingPaths); } catch { }

        return Results.Json(new ImageUploadResponse
        {
            Success = false,
            Message = $"图片上传服务暂不可用 ({ex.StatusCode})"
        }, statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapPost("/api/image/check-images", async (
    CheckImagesRequest request,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { message = "缺少学生ID" });
    }

    if (request.ImageHashes == null || request.ImageHashes.Count == 0)
    {
        return Results.BadRequest(new { message = "缺少图片哈希" });
    }

    try
    {
        var grpcRequest = new CheckImagesExistRequest
        {
            StudentId = request.StudentId,
        };
        grpcRequest.ImageHashes.AddRange(request.ImageHashes);

        var grpcResponse = await studentClient.CheckImagesExistAsync(grpcRequest, cancellationToken: cancellationToken);

        var response = new CheckImagesResponse();
        foreach (var r in grpcResponse.Items)
        {
            response.Results.Add(new ImageExistenceResultItem
            {
                ImageIndex = r.ImageIndex,
                Exists = r.Exists,
                UploadRecordId = r.UploadRecordId,
                CreatedAt = r.CreatedAt
            });
        }

        return Results.Ok(response);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "图片预检服务调用失败, StudentId: {StudentId}", request.StudentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/pending/list", async (
    HttpContext httpContext,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new PendingListResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    var page = int.TryParse(httpContext.Request.Query["page"], out var p) ? p : 1;
    var pageSize = int.TryParse(httpContext.Request.Query["pageSize"], out var ps) ? ps : 10;
    if (pageSize <= 0) pageSize = 10;
    if (pageSize > 50) pageSize = 50;

    try
    {
        var items = new List<PendingItem>();

        var taskItems = new List<PendingItem>();

        var statusList = new[] { 1, 4 };
        foreach (var statusVal in statusList)
        {
            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)statusVal,
                Page = page,
                PageSize = pageSize,
            };

            var grpcResponse = await studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

            foreach (var record in grpcResponse.Items)
            {
                var statusStr = Mappings.UploadStatusToString((int)record.Status);

                var item = new PendingItem
                {
                    RecordType = "upload",
                    SortOrder = statusVal == 4 ? 1 : 2,
                    Id = record.Id,
                    Status = statusStr,
                    CreatedAt = record.CreatedAt,
                    Comments = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                    ImageCount = record.ImagePaths.Count,
                };

                if (record.Status == Ruoyu.Study.Student.Contract.Protos.UploadStatus.Failed)
                {
                    item.FailReason = "图片处理失败，请重新上传";
                }

                if (record.ImagePaths.Count > 0)
                {
                    item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=small";
                    item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=medium";
                    item.ThumbnailUrls = record.ImagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                        .ToList();
                    item.ImageUrls = record.ImagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                        .ToList();
                }

                items.Add(item);
            }
        }

        var allItems = taskItems
            .Concat(items)
            .OrderBy(i => i.SortOrder)
            .ThenByDescending(i => i.CreatedAt)
            .ToList();

        var totalCount = allItems.Count;
        var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;
        var pagedItems = allItems.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return Results.Ok(new PendingListResponse
        {
            Success = true,
            Total = totalCount,
            TotalPages = totalPages,
            Page = page,
            PageSize = pageSize,
            Data = pagedItems,
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "待处理列表查询失败, StudentId: {StudentId}", studentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/upload-record/list", async (
    HttpContext httpContext,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new UploadRecordListResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    var page = int.TryParse(httpContext.Request.Query["page"], out var p) ? p : 1;
    var pageSize = int.TryParse(httpContext.Request.Query["pageSize"], out var ps) ? ps : 10;
    if (pageSize <= 0) pageSize = 10;
    if (pageSize > 50) pageSize = 50;

    var category = httpContext.Request.Query["category"].ToString();

    try
    {
        var items = new List<UploadRecordItem>();
        var totalCount = 0;

        if (category == "pending")
        {
            var statusList = new[] { 1, 2, 4 };
            foreach (var statusVal in statusList)
            {
                var grpcRequest = new GetUploadRecordsRequest
                {
                    StudentId = studentId,
                    Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)statusVal,
                    Page = 1,
                    PageSize = 50,
                };

                var grpcResponse = await studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);

                foreach (var record in grpcResponse.Items)
                {
                    var statusStr = Mappings.UploadStatusToString((int)record.Status);
                    var item = new UploadRecordItem
                    {
                        Id = record.Id,
                        Status = statusStr,
                        CreatedAt = record.CreatedAt,
                        ImageCount = record.ImagePaths.Count,
                        Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                        FailReason = record.Status == Ruoyu.Study.Student.Contract.Protos.UploadStatus.Failed ? "图片处理失败，请重新上传" : null,
                    };

                    if (record.ImagePaths.Count > 0)
                    {
                        item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=small";
                        item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=medium";
                        item.ThumbnailUrls = record.ImagePaths
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                            .ToList();
                        item.ImageUrls = record.ImagePaths
                            .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                            .ToList();
                    }

                    items.Add(item);
                }

                totalCount += (int)grpcResponse.TotalCount;
            }

            items = items.OrderByDescending(i => i.CreatedAt).ToList();
        }
        else
        {
            var grpcRequest = new GetUploadRecordsRequest
            {
                StudentId = studentId,
                Status = (Ruoyu.Study.Student.Contract.Protos.UploadStatus)0,
                Page = page,
                PageSize = pageSize,
            };

            var grpcResponse = await studentClient.GetUploadRecordsAsync(grpcRequest, cancellationToken: cancellationToken);
            totalCount = (int)grpcResponse.TotalCount;

            foreach (var record in grpcResponse.Items)
            {
                var statusStr = Mappings.UploadStatusToString((int)record.Status);
                var item = new UploadRecordItem
                {
                    Id = record.Id,
                    Status = statusStr,
                    CreatedAt = record.CreatedAt,
                    ImageCount = record.ImagePaths.Count,
                    Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
                    FailReason = record.Status == Ruoyu.Study.Student.Contract.Protos.UploadStatus.Failed ? "图片处理失败，请重新上传" : null,
                };

                if (record.ImagePaths.Count > 0)
                {
                    item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=small";
                    item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=medium";
                    item.ThumbnailUrls = record.ImagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                        .ToList();
                    item.ImageUrls = record.ImagePaths
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                        .ToList();
                }

                items.Add(item);
            }
        }

        var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

        return Results.Ok(new UploadRecordListResponse
        {
            Success = true,
            Total = totalCount,
            TotalPages = totalPages,
            Page = page,
            PageSize = pageSize,
            Data = items,
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "上传记录列表查询失败, StudentId: {StudentId}", studentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/upload-record/{id}", async (
    string id,
    HttpContext httpContext,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new UploadRecordDetailResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    try
    {
        var grpcRequest = new GetUploadRecordRequest
        {
            RecordId = id,
            StudentId = studentId,
        };

        var record = await studentClient.GetUploadRecordAsync(grpcRequest, cancellationToken: cancellationToken);

        if (record == null || string.IsNullOrWhiteSpace(record.Id))
        {
            return Results.Ok(new UploadRecordDetailResponse
            {
                Success = false,
                Message = "记录不存在"
            });
        }

        var statusStr = Mappings.UploadStatusToString((int)record.Status);
        var item = new UploadRecordItem
        {
            Id = record.Id,
            Status = statusStr,
            CreatedAt = record.CreatedAt,
            ImageCount = record.ImagePaths.Count,
            Description = string.IsNullOrWhiteSpace(record.Comments) ? null : record.Comments,
            FailReason = record.Status == Ruoyu.Study.Student.Contract.Protos.UploadStatus.Failed ? "图片处理失败，请重新上传" : null,
        };

        if (record.ImagePaths.Count > 0)
        {
            item.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=small";
            item.ImageUrl = $"/api/image?path={Uri.EscapeDataString(record.ImagePaths[0])}&size=medium";
            item.ThumbnailUrls = record.ImagePaths
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                .ToList();
            item.ImageUrls = record.ImagePaths
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                .ToList();
        }

        return Results.Ok(new UploadRecordDetailResponse
        {
            Success = true,
            Data = item,
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.Ok(new UploadRecordDetailResponse
        {
            Success = false,
            Message = "记录不存在"
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "上传记录详情查询失败, Id: {Id}", id);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapDelete("/api/upload-record/{id}/image/{imageIndex}", async (
    string id,
    int imageIndex,
    HttpContext httpContext,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new { success = false, message = "缺少学生ID" });
    }

    try
    {
        var grpcRequest = new RemoveImageFromRecordRequest
        {
            RecordId = id,
            StudentId = studentId,
            ImageIndex = imageIndex,
        };

        var result = await studentClient.RemoveImageFromRecordAsync(grpcRequest, cancellationToken: cancellationToken);

        return Results.Ok(new
        {
            success = result.Success,
            message = result.Message,
            recordDeleted = result.RecordDeleted,
            imageCount = result.RemainingImageCount,
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.Ok(new { success = false, message = "记录不存在或无权操作" });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "删除图片失败, RecordId: {Id}, ImageIndex: {Index}", id, imageIndex);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapDelete("/api/upload-record/{id}", async (
    string id,
    HttpContext httpContext,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new UploadRecordDeleteResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    try
    {
        var deleteRequest = new DeleteUploadRecordRequest
        {
            RecordId = id,
            StudentId = studentId,
        };

        await studentClient.DeleteUploadRecordAsync(deleteRequest, cancellationToken: cancellationToken);

        return Results.Ok(new UploadRecordDeleteResponse
        {
            Success = true,
            Message = "删除成功"
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.Ok(new UploadRecordDeleteResponse
        {
            Success = false,
            Message = "记录不存在或无权操作"
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "上传记录删除失败, Id: {Id}", id);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapDelete("/api/mistake/{id}", async (
    string id,
    HttpContext httpContext,
    MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new MistakeDeleteResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    try
    {
        var getResponse = await mistakeClient.GetMistakeAsync(new GetMistakeRequest
        {
            MistakeId = id,
            StudentId = studentId,
        }, cancellationToken: cancellationToken);

        if (getResponse.Mistake?.Status == MistakeStatus.Processed)
        {
            return Results.Ok(new MistakeDeleteResponse
            {
                Success = false,
                Message = "该错题已归档，无法删除"
            });
        }

        await mistakeClient.DeleteMistakeAsync(new Ruoyu.Study.Mistake.Contract.Protos.IdRequest { Id = id }, cancellationToken: cancellationToken);

        return Results.Ok(new MistakeDeleteResponse
        {
            Success = true,
            Message = "删除成功"
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.Ok(new MistakeDeleteResponse
        {
            Success = false,
            Message = "错题不存在或无权操作"
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "错题删除服务调用失败, Id: {Id}", id);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/mistake/list", async (
    HttpContext httpContext,
    MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new MistakeListResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    var page = int.TryParse(httpContext.Request.Query["page"], out var p) ? p : 1;
    var pageSize = int.TryParse(httpContext.Request.Query["pageSize"], out var ps) ? ps : 10;
    if (pageSize <= 0) pageSize = 10;
    if (pageSize > 50) pageSize = 50;

    var subjectStr = httpContext.Request.Query["subject"].ToString();
    var gradeStr = httpContext.Request.Query["grade"].ToString();

    var subjectVal = Mappings.NameToSubject(subjectStr);
    var gradeVal = Mappings.NameToGrade(gradeStr);

    try
    {
        var grpcRequest = new GetMistakeListRequest
        {
            StudentId = studentId,
            Page = page,
            Size = pageSize,
        };
        if (subjectVal > 0) grpcRequest.Subject = subjectVal;
        if (gradeVal > 0) grpcRequest.Grade = gradeVal;

        var grpcResponse = await mistakeClient.GetMistakeListAsync(grpcRequest, cancellationToken: cancellationToken);

        var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
        var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

        var items = new List<MistakeItem>();

        var detailTasks = grpcResponse.Items.Select(async item =>
        {
            var mistakeItem = new MistakeItem
            {
                Id = item.Id,
                Status = (int)item.Status,
                CreatedAt = item.CreatedAt,
                Subject = item.Subject,
                SubjectName = Mappings.SubjectToName(item.Subject),
                Grade = item.Grade,
                GradeName = Mappings.GradeToName(item.Grade),
                Type = item.Type,
                ErrorTypeName = Mappings.ErrorTypeToName(item.Type),
            };

            try
            {
                var detailResponse = await mistakeClient.GetMistakeAsync(new GetMistakeRequest
                {
                    MistakeId = item.Id,
                    StudentId = studentId,
                }, cancellationToken: cancellationToken);

                var images = detailResponse.Detail?.OriginalImages ?? [];
                mistakeItem.ImageCount = images.Count;

                if (images.Count > 0)
                {
                    mistakeItem.ThumbnailUrl = $"/api/image?path={Uri.EscapeDataString(images[0])}&size=small";
                    mistakeItem.ImageUrl = $"/api/image?path={Uri.EscapeDataString(images[0])}&size=medium";
                    mistakeItem.ThumbnailUrls = images
                        .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                        .ToList();
                }

                mistakeItem.Description = detailResponse.Detail?.Comments;
            }
            catch (RpcException ex)
            {
                logger.LogDebug(ex, "获取错题详情失败, Id: {Id}", item.Id);
            }

            return mistakeItem;
        }).ToList();

        var detailResults = await Task.WhenAll(detailTasks);
        items.AddRange(detailResults);

        return Results.Ok(new MistakeListResponse
        {
            Success = true,
            Total = totalCount,
            TotalPages = totalPages,
            Page = page,
            PageSize = pageSize,
            Data = items,
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "错题列表查询失败, StudentId: {StudentId}", studentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/mistake/{id}", async (
    string id,
    HttpContext httpContext,
    MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var studentId = httpContext.Request.Query["studentId"].ToString();

    try
    {
        var grpcRequest = new GetMistakeRequest
        {
            MistakeId = id,
        };
        if (!string.IsNullOrWhiteSpace(studentId))
        {
            grpcRequest.StudentId = studentId;
        }

        var grpcResponse = await mistakeClient.GetMistakeAsync(grpcRequest, cancellationToken: cancellationToken);

        if (grpcResponse.Mistake == null)
        {
            return Results.Ok(new MistakeDetailResponse
            {
                Success = false,
                Message = "错题不存在"
            });
        }

        var mistake = grpcResponse.Mistake;
        var detail = grpcResponse.Detail;

        var imageUrls = new List<string>();
        var thumbnailUrls = new List<string>();
        if (detail?.OriginalImages.Count > 0)
        {
            imageUrls = detail.OriginalImages
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=medium")
                .ToList();
            thumbnailUrls = detail.OriginalImages
                .Select(p => $"/api/image?path={Uri.EscapeDataString(p)}&size=small")
                .ToList();
        }

        return Results.Ok(new MistakeDetailResponse
        {
            Success = true,
            Data = new MistakeDetailItem
            {
                Id = mistake.Id,
                Status = (int)mistake.Status,
                StatusName = Mappings.StatusToName((int)mistake.Status),
                CreatedAt = mistake.CreatedAt,
                Subject = mistake.Subject,
                SubjectName = Mappings.SubjectToName(mistake.Subject),
                Grade = mistake.Grade,
                GradeName = Mappings.GradeToName(mistake.Grade),
                Type = mistake.Type,
                ErrorTypeName = Mappings.ErrorTypeToName(mistake.Type),
                ImageUrls = imageUrls,
                ThumbnailUrls = thumbnailUrls,
                ImageCount = imageUrls.Count,
                Description = detail?.Comments,
            }
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
    {
        return Results.Ok(new MistakeDetailResponse
        {
            Success = false,
            Message = "错题不存在或无权操作"
        });
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "错题详情查询失败, Id: {Id}", id);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/image", async (
    HttpContext httpContext,
    IOssService ossService,
    ThumbnailService thumbnailService,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var objectPath = httpContext.Request.Query["path"].ToString();
    logger.LogInformation(">>> /api/image 请求进入, Path: {Path}, RawQs: {RawQs}", objectPath, httpContext.Request.QueryString);

    if (string.IsNullOrWhiteSpace(objectPath))
    {
        return Results.BadRequest(new { message = "缺少图片路径" });
    }

    if (objectPath.Contains("..") || objectPath.StartsWith("/") || objectPath.StartsWith("\\"))
    {
        return Results.BadRequest(new { message = "非法路径" });
    }

    var sizeStr = httpContext.Request.Query["size"].ToString().ToLowerInvariant();
    var size = sizeStr switch
    {
        "small" => ImageSize.Small,
        "thumbnail" or "thumb" or "t" => ImageSize.Thumbnail,
        "medium" or "m" => ImageSize.Medium,
        _ => ImageSize.Full,
    };

    Stream? stream = null;
    try
    {
        var exists = await ossService.ObjectExistsAsync(objectPath);
        if (!exists)
        {
            logger.LogWarning("OSS 对象不存在, Path: {Path}", objectPath);
            return Results.NotFound();
        }

        stream = await ossService.DownloadAsync(objectPath);
        var streamLength = stream.Length;
        logger.LogInformation("OSS 下载完成, Path: {Path}, StreamLength: {StreamLength}", objectPath, streamLength);

        if (streamLength == 0)
        {
            logger.LogWarning("OSS 返回空流但对象存在, Path: {Path}", objectPath);
            await stream.DisposeAsync();
            return Results.NotFound();
        }

        if (streamLength < 16)
        {
            var peek = new byte[streamLength];
            await stream.ReadAsync(peek, 0, peek.Length);
            var hex = Convert.ToHexString(peek);
            logger.LogWarning("OSS 返回数据过小, Path: {Path}, Length: {Length}, Hex: {Hex}", objectPath, streamLength, hex);
            await stream.DisposeAsync();
            return Results.NotFound();
        }

        if (size == ImageSize.Full)
        {
            var fullContentType = GetContentType(objectPath);
            httpContext.Response.Headers.CacheControl = "public, max-age=3600";
            httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.Stream(stream, fullContentType);
        }

        var (thumbData, thumbContentType) = await thumbnailService.GenerateThumbnailAsync(stream, objectPath, size);
        await stream.DisposeAsync();
        httpContext.Response.Headers.CacheControl = "public, max-age=7200";
        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.Bytes(thumbData, thumbContentType);
    }
    catch (Exception ex)
    {
        if (stream != null)
        {
            await stream.DisposeAsync();
        }
        logger.LogWarning(ex, "图片加载失败, Path: {Path}, Size: {Size}", objectPath, sizeStr);
        return Results.NotFound();
    }
});

app.MapGet("/", () => "User WebApi is running.");

app.MapGet("/health", () => Results.Ok("healthy"));

static string? ExtractClaim(Dictionary<string, object>? claims, string key)
{
    if (claims == null || !claims.TryGetValue(key, out var value) || value == null)
        return null;

    if (value is System.Text.Json.JsonElement jsonElement)
    {
        return jsonElement.ValueKind switch
        {
            System.Text.Json.JsonValueKind.String => jsonElement.GetString(),
            System.Text.Json.JsonValueKind.Number => jsonElement.GetRawText(),
            _ => jsonElement.ToString()
        };
    }

    return value.ToString();
}

static string GetContentType(string objectPath)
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

app.Run();
