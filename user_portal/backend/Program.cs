using Grpc.Core;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;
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

app.MapGet("/", () => "User WebApi is running.");

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();
