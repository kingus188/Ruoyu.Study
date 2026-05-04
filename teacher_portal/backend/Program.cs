using Grpc.Core;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;
using TeacherWebApi.Database;
using TeacherWebApi.Models;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

var appId = builder.Configuration["IdentityService:AppId"];
var appSecret = builder.Configuration["IdentityService:AppSecret"];
if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
{
    throw new InvalidOperationException(
        "IdentityService:AppId and IdentityService:AppSecret must be configured. " +
        "Register an app in Identity service and set these values before starting.");
}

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

builder.Services.AddSingleton<TeacherDbService>();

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
    TeacherDbService teacherDb,
    IConfiguration configuration,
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

    if (!teacherDb.IsTeacherByPhone(request.Phone))
    {
        return Results.Ok(new TeacherLoginResponse
        {
            Success = false,
            Message = "该账号暂无教师权限，请联系管理员开通",
            IsTeacher = false
        });
    }

    try
    {
        var grpcRequest = new GetTokenRequest
        {
            GrantType = "sms",
            AppId = configuration["IdentityService:AppId"],
            AppSecret = configuration["IdentityService:AppSecret"],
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

        if (response.UserInfo != null && !string.IsNullOrWhiteSpace(response.UserInfo.UserId))
        {
            teacherDb.UpdateUserId(request.Phone, response.UserInfo.UserId);
        }

        var isTeacher = false;
        if (response.UserInfo != null && response.UserInfo.Roles.Count > 0)
        {
            isTeacher = response.UserInfo.Roles.Any(r =>
                string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase));
        }

        if (!isTeacher)
        {
            logger.LogError("Teacher role not found in JWT for phone {Phone}, callback may not be registered or failed", request.Phone);
            return Results.Ok(new TeacherLoginResponse
            {
                Success = false,
                Message = "教师权限验证失败，请确认回调服务已正确配置",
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
            IsTeacher = isTeacher,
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

app.MapPost("/api/auth/callback", (
    CallbackRequest request,
    TeacherDbService teacherDb,
    ILogger<Program> logger) =>
{
    logger.LogInformation("Identity callback received for user_id: {UserId}", request.UserId);

    if (string.IsNullOrWhiteSpace(request.UserId))
    {
        return Results.Ok(new CallbackResponse());
    }

    var isTeacher = teacherDb.IsTeacherByUserId(request.UserId);
    if (!isTeacher)
    {
        return Results.Ok(new CallbackResponse());
    }

    return Results.Ok(new CallbackResponse
    {
        Roles = ["teacher"]
    });
});

app.MapPost("/api/auth/sso", async (
    HttpContext httpContext,
    AuthGrpcService.AuthGrpcServiceClient authClient,
    TeacherDbService teacherDb,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var allowedOrigins = configuration.GetSection("Sso:AllowedOrigins").Get<string[]>()
        ?? ["http://localhost:5173"];
    var origin = httpContext.Request.Headers.Origin.ToString();
    if (!string.IsNullOrWhiteSpace(origin) && !allowedOrigins.Contains(origin))
    {
        logger.LogWarning("SSO request rejected from disallowed origin: {Origin}", origin);
        return Results.Forbid();
    }

    var refreshToken = httpContext.Request.Form["refreshToken"].ToString();
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
        return Results.BadRequest("Missing refresh token");
    }

    try
    {
        var grpcRequest = new GetTokenRequest
        {
            GrantType = "refresh_token",
            AppId = configuration["IdentityService:AppId"],
            AppSecret = configuration["IdentityService:AppSecret"],
            RefreshToken = new RefreshTokenCredential
            {
                RefreshToken = refreshToken
            }
        };

        var response = await authClient.GetTokenAsync(grpcRequest);

        if (!response.Success)
        {
            logger.LogWarning("SSO token exchange failed: {Message}", response.Message);
            return Results.Content(
                "<html><body><script>" +
                "localStorage.removeItem('teacherAuthToken');" +
                "localStorage.removeItem('teacherRefreshToken');" +
                "localStorage.removeItem('teacherData');" +
                "window.location.href='/?sso=failed';" +
                "</script></body></html>",
                "text/html");
        }

        var isTeacher = response.UserInfo?.Roles.Any(r =>
            string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase)) ?? false;

        if (!isTeacher)
        {
            logger.LogWarning("SSO user {UserId} does not have teacher role", response.UserInfo?.UserId);
            return Results.Content(
                "<html><body><script>" +
                "localStorage.removeItem('teacherAuthToken');" +
                "localStorage.removeItem('teacherRefreshToken');" +
                "localStorage.removeItem('teacherData');" +
                "window.location.href='/?sso=no_permission';" +
                "</script></body></html>",
                "text/html");
        }

        var accessToken = response.AccessToken;
        var newRefreshToken = response.RefreshToken;
        var userInfoJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            userId = response.UserInfo?.UserId ?? "",
            username = response.UserInfo?.Username ?? "",
            phone = "",
            authMethod = response.UserInfo?.AuthMethod ?? "",
            roles = response.UserInfo?.Roles.ToList() ?? []
        });

        logger.LogInformation("SSO login success for user {UserId}", response.UserInfo?.UserId);

        return Results.Content(
            "<html><body><script>" +
            $"localStorage.setItem('teacherAuthToken', '{accessToken}');" +
            $"localStorage.setItem('teacherRefreshToken', '{newRefreshToken}');" +
            $"localStorage.setItem('teacherData', JSON.stringify({{userInfo: {userInfoJson}, isTeacher: true}}));" +
            "window.location.href='/';" +
            "</script></body></html>",
            "text/html");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "SSO token exchange error");
        return Results.Content(
            "<html><body><script>" +
            "window.location.href='/?sso=error';" +
            "</script></body></html>",
            "text/html");
    }
});

app.MapGet("/api/auth/check-teacher", (
    HttpContext httpContext,
    TeacherDbService teacherDb,
    IConfiguration configuration) =>
{
    var authResult = ValidateAdminRequest(httpContext, configuration);
    if (authResult != null) return authResult;

    var userId = httpContext.Request.Query["userId"].ToString();
    var phone = httpContext.Request.Query["phone"].ToString();

    var isTeacher = false;
    if (!string.IsNullOrWhiteSpace(userId))
        isTeacher = teacherDb.IsTeacherByUserId(userId);
    if (!isTeacher && !string.IsNullOrWhiteSpace(phone))
        isTeacher = teacherDb.IsTeacherByPhone(phone);

    return Results.Ok(new { isTeacher });
});

app.MapGet("/api/auth/me", (
    HttpContext httpContext,
    TeacherDbService teacherDb,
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

        var jwtRoles = ExtractRolesFromClaims(claims);
        var isTeacher = jwtRoles.Contains("teacher", StringComparer.OrdinalIgnoreCase);

        if (!isTeacher && !string.IsNullOrWhiteSpace(userId))
        {
            isTeacher = teacherDb.IsTeacherByUserId(userId);
        }

        if (!isTeacher && !string.IsNullOrWhiteSpace(phone))
        {
            isTeacher = teacherDb.IsTeacherByPhone(phone);
        }

        return Results.Ok(new TeacherLoginResponse
        {
            Success = true,
            IsTeacher = isTeacher,
            UserInfo = new TeacherUserInfo
            {
                UserId = userId,
                Username = username,
                Phone = phone,
                AuthMethod = "Token",
                Roles = jwtRoles
            }
        });
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Token parse failed");
        return Results.Unauthorized();
    }
});

app.MapGet("/api/admin/teachers", (
    HttpContext httpContext,
    TeacherDbService teacherDb,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var authResult = ValidateAdminRequest(httpContext, configuration);
    if (authResult != null) return authResult;

    var teachers = teacherDb.GetAllTeachers();
    return Results.Ok(new { success = true, data = teachers });
});

app.MapPost("/api/admin/teachers", (
    AddTeacherRequest request,
    HttpContext httpContext,
    TeacherDbService teacherDb,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var authResult = ValidateAdminRequest(httpContext, configuration);
    if (authResult != null) return authResult;

    if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 11)
    {
        return Results.BadRequest(new { success = false, message = "手机号格式不正确" });
    }

    var existing = teacherDb.GetByPhone(request.Phone);
    if (existing != null)
    {
        return Results.Ok(new { success = false, message = "该手机号已是教师账号", data = existing });
    }

    var teacher = teacherDb.AddTeacher(request.Phone, request.Username);
    logger.LogInformation("Teacher added: Phone={Phone}, Username={Username}", request.Phone, request.Username);

    return Results.Ok(new { success = true, data = teacher });
});

app.MapDelete("/api/admin/teachers/{phone}", (
    string phone,
    HttpContext httpContext,
    TeacherDbService teacherDb,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var authResult = ValidateAdminRequest(httpContext, configuration);
    if (authResult != null) return authResult;

    var removed = teacherDb.RemoveTeacher(phone);
    if (!removed)
    {
        return Results.Ok(new { success = false, message = "该手机号不是教师账号" });
    }

    logger.LogInformation("Teacher removed: Phone={Phone}", phone);
    return Results.Ok(new { success = true });
});

app.MapGet("/", () => "Teacher Portal WebApi is running.");

app.MapGet("/health", () => Results.Ok("healthy"));

static IResult? ValidateAdminRequest(HttpContext httpContext, IConfiguration configuration)
{
    var adminApiKey = configuration["Admin:ApiKey"];
    if (string.IsNullOrWhiteSpace(adminApiKey))
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    if (!httpContext.Request.Headers.TryGetValue("X-Admin-Key", out var key) || key != adminApiKey)
    {
        return Results.Unauthorized();
    }

    return null;
}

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

static List<string> ExtractRolesFromClaims(Dictionary<string, object>? claims)
{
    if (claims == null) return [];

    if (claims.TryGetValue("role", out var roleValue) && roleValue is System.Text.Json.JsonElement roleElement)
    {
        if (roleElement.ValueKind == System.Text.Json.JsonValueKind.String)
            return [roleElement.GetString() ?? ""];
        if (roleElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            return roleElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList();
    }

    if (claims.TryGetValue("roles", out var rolesValue) && rolesValue is System.Text.Json.JsonElement rolesElement)
    {
        if (rolesElement.ValueKind == System.Text.Json.JsonValueKind.String)
            return [rolesElement.GetString() ?? ""];
        if (rolesElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            return rolesElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList();
    }

    if (claims.TryGetValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role", out var msRoleValue)
        && msRoleValue is System.Text.Json.JsonElement msRoleElement)
    {
        if (msRoleElement.ValueKind == System.Text.Json.JsonValueKind.String)
            return [msRoleElement.GetString() ?? ""];
        if (msRoleElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            return msRoleElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList();
    }

    return [];
}

app.Run();
