using Grpc.Core;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;
using TeacherWebApi.Models;
using TeacherWebApi.Services;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5174"];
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

builder.Services.AddSingleton<TeacherAuthService>();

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

    logger.LogInformation("SMS code request for teacher portal, Phone: {Phone}", request.Phone);

    return Results.Ok(new { success = true, message = "验证码已发送" });
});

app.MapPost("/api/auth/sms-login", async (
    SmsLoginRequest request,
    AuthGrpcService.AuthGrpcServiceClient authClient,
    TeacherAuthService teacherAuthService,
    CancellationToken cancellationToken,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Code))
    {
        return Results.BadRequest(new TeacherLoginResponse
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
            return Results.Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = response.Message
            });
        }

        if (!teacherAuthService.IsTeacherPhone(request.Phone))
        {
            return Results.Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = "该账号暂无教师权限，请联系管理员开通",
                IsTeacher = false
            });
        }

        var loginResult = new TeacherLoginResponse
        {
            Success = true,
            Message = response.Message,
            AccessToken = response.AccessToken,
            RefreshToken = response.RefreshToken,
            ExpiresIn = response.ExpiresIn,
            ExpiresAt = response.ExpiresAt,
            IsTeacher = true,
            UserInfo = response.UserInfo == null ? null : new TeacherUserInfo
            {
                UserId = response.UserInfo.UserId,
                Username = response.UserInfo.Username,
                Phone = request.Phone,
                AuthMethod = response.UserInfo.AuthMethod,
                Roles = response.UserInfo.Roles.ToList()
            }
        };

        return Results.Ok(loginResult);
    }
    catch (RpcException ex)
    {
        logger.LogError(ex, "Identity service call failed, Phone: {Phone}", request.Phone);
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/auth/me", (
    HttpContext httpContext,
    TeacherAuthService teacherAuthService,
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
            logger.LogWarning("JWT payload parse failed, cannot extract userId");
            return Results.Unauthorized();
        }

        var username = ExtractClaim(claims, "username")
                       ?? ExtractClaim(claims, "name")
                       ?? string.Empty;

        var phone = ExtractClaim(claims, "phone")
                    ?? ExtractClaim(claims, "phone_number")
                    ?? string.Empty;

        var isTeacher = teacherAuthService.IsTeacherPhone(phone);

        return Results.Ok(new TeacherLoginResponse
        {
            Success = true,
            IsTeacher = isTeacher,
            UserInfo = new TeacherUserInfo
            {
                UserId = userId,
                Username = username,
                Phone = phone,
                AuthMethod = "Token"
            }
        });
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Token parse failed");
        return Results.Unauthorized();
    }
});

app.MapGet("/", () => "Teacher Portal WebApi is running.");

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

app.Run();
