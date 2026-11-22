using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// Ownership tests for the shared MistakeUploadBff controllers hosted by User Portal.
/// Every student-bound endpoint must forward only a student the account may access,
/// deny everything else with 403 STUDENT_FORBIDDEN, and make no Student call when denied.
/// </summary>
public class StudentOwnershipFilterTests : TestBase
{
    private const string OwnStudentId = "own-student";
    private const string OtherStudentId = "other-student";

    // Student operations that must only ever receive the verified student ID (first argument).
    private static readonly HashSet<string> StudentScopedOperations = new()
    {
        nameof(IStudentHttpClient.GetUploadRecordsAsync),
        nameof(IStudentHttpClient.GetUploadRecordAsync),
        nameof(IStudentHttpClient.GetUploadRecordStrictAsync),
        nameof(IStudentHttpClient.DeleteUploadRecordAsync),
        nameof(IStudentHttpClient.RemoveImageFromRecordAsync),
        nameof(IStudentHttpClient.AppendImagesToRecordAsync),
        nameof(IStudentHttpClient.ResetUploadRecordStatusAsync),
        nameof(IStudentHttpClient.UploadImagesByPathsAsync),
        nameof(IStudentHttpClient.CheckImagesExistAsync),
    };

    public static IEnumerable<object[]> StudentBoundEndpoints() => OwnershipRequests.All.Select(name => new object[] { name });
    public static IEnumerable<object[]> BodyEndpoints() => OwnershipRequests.WithBody.Select(name => new object[] { name });

    public StudentOwnershipFilterTests(CustomWebApplicationFactory factory) : base(factory)
    {
        Factory.StudentFetcherException = null;
        Factory.AllowedStudents = new List<StudentInfo> { new() { Id = OwnStudentId, Name = "Own" } };
        Factory.FetcherRequestedAccountIds.Clear();
        Factory.MockStudentClient.Reset();
        OwnershipRequests.SetupStudentSuccess(Factory.MockStudentClient);
    }

    [Theory]
    [InlineData("image-upload")]
    [InlineData("append-images")]
    [InlineData("resubmit")]
    public async Task LegacyMistakeWritesAreNotRouted(string endpoint)
    {
        SetupAuthenticatedClient();
        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, OwnStudentId));
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        StudentOperationCalls().Should().BeEmpty();
    }

    private List<Moq.IInvocation> StudentOperationCalls() => Factory.MockStudentClient.Invocations
        .Where(invocation => StudentScopedOperations.Contains(invocation.Method.Name))
        .ToList();

    private static async Task AssertStudentForbiddenAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"success\":false").And.Contain("\"errorCode\":\"STUDENT_FORBIDDEN\"");
    }

    [Theory]
    [MemberData(nameof(StudentBoundEndpoints))]
    public async Task OtherStudent_Returns403AndMakesNoStudentCall(string endpoint)
    {
        SetupAuthenticatedClient();

        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, OtherStudentId));

        await AssertStudentForbiddenAsync(response);
        StudentOperationCalls().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(StudentBoundEndpoints))]
    public async Task OwnStudentWithDifferentCasing_SucceedsAndForwardsCanonicalId(string endpoint)
    {
        SetupAuthenticatedClient();

        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, OwnStudentId.ToUpperInvariant()));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var calls = StudentOperationCalls();
        calls.Should().NotBeEmpty();
        calls.Select(call => call.Arguments[0]).Should().AllBeEquivalentTo(OwnStudentId);
        Factory.FetcherRequestedAccountIds.Should().Equal("test-user-id");
    }

    [Theory]
    [MemberData(nameof(StudentBoundEndpoints))]
    public async Task StudentInfoFailure_FailsClosed(string endpoint)
    {
        SetupAuthenticatedClient();
        Factory.StudentFetcherException = new HttpRequestException("student info unavailable");

        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, OwnStudentId));

        await AssertStudentForbiddenAsync(response);
        StudentOperationCalls().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(StudentBoundEndpoints))]
    public async Task MissingStudentId_Returns403WithoutLookup(string endpoint)
    {
        SetupAuthenticatedClient();

        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, null));

        await AssertStudentForbiddenAsync(response);
        StudentOperationCalls().Should().BeEmpty();
        Factory.FetcherCallCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(StudentBoundEndpoints))]
    public async Task MissingAccountId_Returns403(string endpoint)
    {
        Client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", OwnershipRequests.TokenWithoutAccountId());

        using var response = await Client.SendAsync(OwnershipRequests.Build(endpoint, OwnStudentId));

        await AssertStudentForbiddenAsync(response);
        StudentOperationCalls().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(BodyEndpoints))]
    public async Task QueryAndBodyStudentIdsDiffer_Returns403(string endpoint)
    {
        SetupAuthenticatedClient();

        using var ownBodyOtherQuery = await Client.SendAsync(
            OwnershipRequests.Build(endpoint, OwnStudentId, queryStudentId: OtherStudentId));
        using var otherBodyOwnQuery = await Client.SendAsync(
            OwnershipRequests.Build(endpoint, OtherStudentId, queryStudentId: OwnStudentId));

        await AssertStudentForbiddenAsync(ownBodyOtherQuery);
        await AssertStudentForbiddenAsync(otherBodyOwnQuery);
        StudentOperationCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task RepeatedQueryStudentId_Returns403()
    {
        SetupAuthenticatedClient();

        using var response = await Client.GetAsync(
            $"/api/upload-record/list?studentId={OwnStudentId}&studentId={OtherStudentId}");

        await AssertStudentForbiddenAsync(response);
        StudentOperationCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task UploadPart_WithoutStudentId_StillStagesWithoutOwnershipLookup()
    {
        SetupAuthenticatedClient();
        Factory.MockStudentClient
            .Setup(c => c.StageImageAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StageImageResult { Success = true, StagingPath = "uploads/staging/abc123/upload.jpg" });
        using var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
        image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        form.Add(image, "image", "upload.jpg");

        using var response = await Client.PostAsync("/api/image/upload-part", form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"partId\":\"abc123\"");
        Factory.FetcherCallCount.Should().Be(0);
    }

    [Fact]
    public async Task AnonymousImageRedirect_IsUnchanged()
    {
        Factory.MockStudentClient
            .Setup(c => c.GetPresignedUrlAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PresignedUrlResult { Url = "https://oss.example.invalid/signed" });

        using var response = await Client.GetAsync("/api/image?path=uploads/abc/upload.jpg&size=small");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.AbsoluteUri.Should().Be("https://oss.example.invalid/signed");
        Factory.FetcherCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Unauthenticated_Returns401()
    {
        using var response = await Client.SendAsync(OwnershipRequests.Build("upload-record-list", OwnStudentId));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        StudentOperationCalls().Should().BeEmpty();
    }
}

/// <summary>
/// Verifies that caller cancellation during the ownership lookup propagates instead of
/// being converted into a 403 or 502, and that no Student operation runs.
/// </summary>
public class StudentOwnershipFilterCancellationTests : IClassFixture<StudentOwnershipFilterCancellationTests.BlockingFetcherFactory>
{
    private readonly BlockingFetcherFactory _factory;

    public StudentOwnershipFilterCancellationTests(BlockingFetcherFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("pending-list")]
    [InlineData("check-images")]
    public async Task CallerCancellationDuringLookup_PropagatesAndStopsTheFlow(string endpoint)
    {
        _factory.Fetcher.Reset();
        _factory.MockStudentClient.Invocations.Clear();
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", OwnershipRequests.Token("test-user-id"));
        using var caller = new CancellationTokenSource();

        var pending = client.SendAsync(OwnershipRequests.Build(endpoint, "own-student"), caller.Token);
        await _factory.Fetcher.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        caller.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await _factory.Fetcher.Canceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _factory.MockStudentClient.Invocations
            .Where(invocation => invocation.Method.Name != nameof(IStudentHttpClient.GetStudentsByIdentityAccountIdAsync))
            .Should().BeEmpty();
    }

    public sealed class BlockingFetcherFactory : CustomWebApplicationFactory
    {
        public BlockingFetcher Fetcher { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll(typeof(IStudentInfoFetcher));
                services.AddSingleton<IStudentInfoFetcher>(Fetcher);
            });
        }
    }

    public sealed class BlockingFetcher : IStudentInfoFetcher
    {
        public Task<List<StudentInfo>> FetchStrictAsync(string userId, CancellationToken cancellationToken) =>
            FetchAsync(userId, cancellationToken);

        public TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Canceled { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Reset()
        {
            Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public async Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                if (cancellationToken.IsCancellationRequested) Canceled.TrySetResult();
            }
            return new List<StudentInfo>();
        }
    }
}

/// <summary>
/// Request builders for every student-bound shared upload endpoint exposed by User Portal.
/// </summary>
internal static class OwnershipRequests
{
    public static readonly string[] All =
    {
        "pending-list", "pending-batch-status", "upload-record-list", "upload-record-detail",
        "upload-record-delete", "upload-record-delete-image",
        "check-images",
    };

    public static readonly string[] WithBody = { "check-images" };

    /// <summary>
    /// Builds a request. For query endpoints the student ID goes to the query; for body
    /// endpoints it goes to the body and <paramref name="queryStudentId"/> optionally adds a query value.
    /// </summary>
    public static HttpRequestMessage Build(string endpoint, string? studentId, string? queryStudentId = null)
    {
        var query = studentId == null ? string.Empty : $"?studentId={Uri.EscapeDataString(studentId)}";
        var bodyQuery = queryStudentId == null ? string.Empty : $"?studentId={Uri.EscapeDataString(queryStudentId)}";
        var bodyStudentId = studentId ?? string.Empty;
        return endpoint switch
        {
            "pending-list" => new HttpRequestMessage(HttpMethod.Get, "/api/pending/list" + query),
            "pending-batch-status" => new HttpRequestMessage(HttpMethod.Post, "/api/pending/batch-status" + query)
            {
                Content = JsonContent.Create(new { ids = new[] { "record-1" } }),
            },
            "upload-record-list" => new HttpRequestMessage(HttpMethod.Get, "/api/upload-record/list" + query),
            "upload-record-detail" => new HttpRequestMessage(HttpMethod.Get, "/api/upload-record/record-1" + query),
            "upload-record-delete" => new HttpRequestMessage(HttpMethod.Delete, "/api/upload-record/record-1" + query),
            "upload-record-delete-image" => new HttpRequestMessage(HttpMethod.Delete, "/api/upload-record/record-1/image/0" + query),
            "resubmit" => new HttpRequestMessage(HttpMethod.Post, "/api/upload-record/record-1/resubmit" + query),
            "append-images" => new HttpRequestMessage(HttpMethod.Post, "/api/upload-record/record-1/append-images" + bodyQuery)
            {
                Content = JsonContent.Create(new { studentId = bodyStudentId, partIds = new[] { "abc123" } }),
            },
            "image-upload" => new HttpRequestMessage(HttpMethod.Post, "/api/image/upload" + bodyQuery)
            {
                Content = JsonContent.Create(new { studentId = bodyStudentId, partIds = new[] { "abc123" } }),
            },
            "check-images" => new HttpRequestMessage(HttpMethod.Post, "/api/image/check-images" + bodyQuery)
            {
                Content = JsonContent.Create(new { studentId = bodyStudentId, imageHashes = new[] { "hash-1" } }),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
        };
    }

    public static void SetupStudentSuccess(Mock<IStudentHttpClient> student)
    {
        student.Setup(c => c.GetUploadRecordsAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordsPage());
        student.Setup(c => c.GetUploadRecordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadRecordDto { Id = "record-1", Status = 5 });
        student.Setup(c => c.DeleteUploadRecordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteRecordResult { Success = true });
        student.Setup(c => c.RemoveImageFromRecordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RemoveImageResult { Success = true });
        student.Setup(c => c.AppendImagesToRecordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<List<string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppendImagesResult { Success = true });
        student.Setup(c => c.ResetUploadRecordStatusAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResetStatusResult { Success = true });
        student.Setup(c => c.UploadImagesByPathsAsync(It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<List<string>?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadImagesResult { Success = true });
        student.Setup(c => c.CheckImagesExistAsync(It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CheckImagesExistResult());
    }

    public static string Token(string userId)
    {
        var claims = new[]
        {
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, userId),
            new System.Security.Claims.Claim("sub", userId),
        };
        return Write(claims);
    }

    public static string TokenWithoutAccountId()
        => Write(new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "no-account") });

    private static string Write(IEnumerable<System.Security.Claims.Claim> claims)
    {
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: "QuantumZhou.Identity",
            audience: "QuantumZhou.microservices",
            claims: claims,
            expires: DateTime.Now.AddHours(1));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }
}
