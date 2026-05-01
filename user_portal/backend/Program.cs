using Grpc.Core;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Mistake.Components.Oss;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using WebApi.Models;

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
    });

    return new MistakeGrpcService.MistakeGrpcServiceClient(channel);
});

builder.Services.AddSingleton<IOssService>(sp =>
{
    var ossOptions = builder.Configuration.GetSection("Oss").Get<OssOptions>() ?? new OssOptions();
    return new S3OssService(
        ossOptions.Endpoint,
        ossOptions.AccessKey,
        ossOptions.SecretKey,
        ossOptions.BucketName);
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
                    Grade = (int)p.Grade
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

app.MapPost("/api/mistake/upload", async (
    HttpContext httpContext,
    MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    var form = await httpContext.Request.ReadFormAsync(cancellationToken);

    var studentId = form["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new MistakeUploadResponse
        {
            Success = false,
            Message = "缺少学生ID"
        });
    }

    var files = form.Files.ToList();
    if (files.Count == 0)
    {
        return Results.BadRequest(new MistakeUploadResponse
        {
            Success = false,
            Message = "请至少上传一张图片"
        });
    }

    var imageBytesList = new List<Google.Protobuf.ByteString>();
    foreach (var file in files)
    {
        if (file.Length == 0) continue;

        using var stream = file.OpenReadStream();
        var buffer = new byte[file.Length];
        await stream.ReadExactlyAsync(buffer, 0, buffer.Length);
        imageBytesList.Add(Google.Protobuf.ByteString.CopyFrom(buffer));
    }

    if (imageBytesList.Count == 0)
    {
        return Results.BadRequest(new MistakeUploadResponse
        {
            Success = false,
            Message = "图片内容为空"
        });
    }

    try
    {
        var grpcRequest = new UploadMistakeRequest
        {
            StudentId = studentId,
        };
        grpcRequest.Images.AddRange(imageBytesList);

        var grpcResponse = await mistakeClient.UploadMistakeAsync(grpcRequest, cancellationToken: cancellationToken);

        var response = new MistakeUploadResponse
        {
            Success = grpcResponse.Success,
            Message = grpcResponse.Success ? "上传成功" : "部分图片已存在于错题本中",
            MistakeId = grpcResponse.Mistake?.Id ?? string.Empty,
            ImageCount = grpcResponse.Detail?.OriginalImages.Count ?? 0
        };

        foreach (var dup in grpcResponse.Duplicates)
        {
            response.Duplicates.Add(new DuplicateImageInfoItem
            {
                ImageIndex = dup.ImageIndex,
                MistakeId = dup.MistakeId,
                CreatedAt = dup.CreatedAt
            });
        }

        return Results.Ok(response);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "错题上传服务调用失败, StudentId: {StudentId}", studentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapPost("/api/mistake/check-images", async (
    CheckImagesRequest request,
    MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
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

        var grpcResponse = await mistakeClient.CheckImagesExistAsync(grpcRequest, cancellationToken: cancellationToken);

        var response = new CheckImagesResponse();
        foreach (var r in grpcResponse.Results)
        {
            response.Results.Add(new ImageExistenceResultItem
            {
                ImageIndex = r.ImageIndex,
                Exists = r.Exists,
                MistakeId = r.MistakeId,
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
    IOssService ossService,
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
                    try
                    {
                        var presignedUrl = await ossService.GetPresignedUrlAsync(images[0], 3600);
                        mistakeItem.ThumbnailUrl = presignedUrl;
                        mistakeItem.ImageUrl = presignedUrl;
                    }
                    catch (Exception ex)
                    {
                        logger.LogDebug(ex, "生成预签名URL失败, Path: {Path}", images[0]);
                    }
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
    IOssService ossService,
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
        if (detail?.OriginalImages.Count > 0)
        {
            try
            {
                imageUrls = await ossService.GetPresignedUrlsAsync(detail.OriginalImages, 3600);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "批量生成预签名URL失败");
            }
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

app.MapGet("/", () => "User WebApi is running.");

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();
