using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Moq.Protected;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;

/// <summary>
/// Base class for integration tests using <see cref="CustomWebApplicationFactory"/>.
/// Resets mocks before each test (via <see cref="IAsyncLifetime"/>) and provides
/// helpers for issuing authenticated requests and stubbing Identity HTTP / gRPC.
/// </summary>
public abstract class TestBase : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    protected const string AdminApiKey = "test-admin-key";

    protected readonly CustomWebApplicationFactory Factory;
    protected readonly HttpClient Client;

    protected TestBase(CustomWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public Task InitializeAsync()
    {
        Factory.ResetMocks();
        Client.DefaultRequestHeaders.Clear();
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ===== Authentication helpers =====

    protected string GenerateJwtToken(
        string userId = "test-user-id",
        string username = "test-user",
        string phone = "13800138000",
        string[]? roles = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Name, username),
            new("sub", userId),
            new("unique_name", username),
            new("auth_method", "Test")
        };

        if (!string.IsNullOrWhiteSpace(phone))
        {
            claims.Add(new Claim("phone", phone));
        }

        if (roles != null)
        {
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
                claims.Add(new Claim("role", role));
            }
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-very-long-secret-key-for-testing-purposes-only"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: "QuantumZhou.Identity",
            audience: "QuantumZhou.microservices",
            claims: claims,
            expires: DateTime.Now.AddHours(24),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    protected void SetupAuthenticatedClient(
        string userId = "test-user-id",
        string username = "test-user",
        string phone = "13800138000",
        string[]? roles = null)
    {
        var token = GenerateJwtToken(userId, username, phone, roles);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    protected void AddAdminApiKey()
    {
        Client.DefaultRequestHeaders.Remove("X-Admin-Key");
        Client.DefaultRequestHeaders.Add("X-Admin-Key", AdminApiKey);
    }

    // ===== Identity HTTP mock helpers =====

    protected void SetupIdentityHttpSuccess<T>(T responseObject)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = JsonContent.Create(responseObject)
            });
    }

    protected void SetupIdentityHttpSuccessAndCapture<T>(T responseObject, Action<HttpRequestMessage> onRequest)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((req, _) => onRequest(req))
            .ReturnsAsync(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = JsonContent.Create(responseObject)
            });
    }

    protected void SetupIdentityHttpFailure(System.Net.HttpStatusCode statusCode)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode));
    }

    protected void SetupIdentityHttpException(System.Exception exception)
    {
        Factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Throws(exception);
    }

    // ===== Student gRPC mock helpers =====

    protected void SetupStudentClientSuccess(StudentListResponse response)
    {
        Factory.MockStudentClient
            .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<GetStudentsByAccountIdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(response));
    }

    protected void SetupStudentClientRpcException()
    {
        Factory.MockStudentClient
            .Setup(x => x.GetStudentsByIdentityAccountIdAsync(
                It.IsAny<GetStudentsByAccountIdRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));
    }

    protected void SetupSetDefaultStudentSuccess(BoolResponse response)
    {
        Factory.MockStudentClient
            .Setup(x => x.SetDefaultStudentAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Returns(GrpcMockHelper.CreateAsyncUnaryCall(response));
    }

    protected void SetupSetDefaultStudentRpcException()
    {
        Factory.MockStudentClient
            .Setup(x => x.SetDefaultStudentAsync(
                It.IsAny<Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest>(),
                It.IsAny<Metadata>(),
                It.IsAny<DateTime?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new RpcException(new Status(StatusCode.Unavailable, "Service unavailable")));
    }
}
