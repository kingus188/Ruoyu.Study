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
    var channel = GrpcChannel.ForAddress(grpcUrl);
    return new AuthGrpcService.AuthGrpcServiceClient(channel);
});

builder.Services.AddSingleton(sp =>
{
    var grpcUrl = builder.Configuration["StudentService:GrpcUrl"] ?? "http://localhost:5005";
    var channel = GrpcChannel.ForAddress(grpcUrl);
    return new StudentLearningGrpcService.StudentLearningGrpcServiceClient(channel);
});

var app = builder.Build();

app.UseCors();

app.MapPost("/api/auth/sms-login", async (
    SmsLoginRequest request,
    AuthGrpcService.AuthGrpcServiceClient authClient,
    StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient) =>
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

        var response = await authClient.GetTokenAsync(grpcRequest);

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
            var studentResponse = await studentClient.GetStudentsByUserIdAsync(
                new GetStudentsByUserIdRequest { UserId = userId });

            if (studentResponse.Profiles.Count == 0)
            {
                loginResult.HasStudent = false;
                loginResult.Students = [];
            }
            else
            {
                loginResult.HasStudent = true;
                loginResult.Students = studentResponse.Profiles.Select(p => new StudentInfo
                {
                    Id = p.Id,
                    Name = p.Name,
                    Grade = p.Grade
                }).ToList();
            }
        }
        catch (RpcException)
        {
            loginResult.HasStudent = false;
            loginResult.Students = [];
        }

        return Results.Ok(loginResult);
    }
    catch (RpcException)
    {
        return Results.StatusCode(StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();
