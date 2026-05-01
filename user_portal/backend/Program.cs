using Grpc.Core;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;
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

var app = builder.Build();

app.UseCors();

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
    var size = int.TryParse(httpContext.Request.Query["size"], out var sz) ? sz : 20;

    try
    {
        var grpcResponse = await mistakeClient.GetMistakeListAsync(new GetMistakeListRequest
        {
            StudentId = studentId,
            Page = page,
            Size = size,
        }, cancellationToken: cancellationToken);

        var result = new MistakeListResponse
        {
            Success = true,
            TotalCount = grpcResponse.PageMeta?.TotalCount ?? 0,
            Page = grpcResponse.PageMeta?.Page ?? page,
            Size = grpcResponse.PageMeta?.Size ?? size,
        };

        foreach (var item in grpcResponse.Items)
        {
            result.Items.Add(new MistakeItem
            {
                Id = item.Id,
                Status = (int)item.Status,
                CreatedAt = item.CreatedAt,
                Subject = item.Subject,
                Grade = item.Grade,
            });
        }

        return Results.Ok(result);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "错题列表查询失败, StudentId: {StudentId}", studentId);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/", () => "User WebApi is running.");

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();
