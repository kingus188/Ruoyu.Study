using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace WebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();
    public Mock<HttpMessageHandler> MockTeacherHandler { get; } = new();
    public Mock<IStudentHttpClient> MockStudentClient { get; } = new();
    public Mock<IMistakeHttpClient> MockMistakeClient { get; } = new();

    /// <summary>
    /// Students accessible to the current test account.
    /// A null value falls back to the real StudentInfoFetcher backed by MockStudentClient.
    /// </summary>
    public List<StudentInfo>? AllowedStudents { get; set; }

    /// <summary>
    /// Exception thrown by the mocked IStudentInfoFetcher, or null for normal behavior.
    /// </summary>
    public Exception? StudentFetcherException
    {
        get => _studentFetcherException;
        set
        {
            _studentFetcherException = value;
            // The failure path must take precedence over a previously configured student list.
            if (value != null) AllowedStudents = null;
        }
    }
    private Exception? _studentFetcherException;

    /// <summary>
    /// Account IDs received by IStudentInfoFetcher.FetchAsync.
    /// </summary>
    public List<string> FetcherRequestedAccountIds { get; } = new();

    /// <summary>
    /// Number of calls made to IStudentInfoFetcher.FetchAsync.
    /// </summary>
    public int FetcherCallCount => FetcherRequestedAccountIds.Count;

    /// <summary>
    /// Captures outbound requests sent to HomeworkService.
    /// </summary>
    public FakeHomeworkHandler HomeworkHandler { get; } = new();

    public CustomWebApplicationFactory()
    {
        SetLearnerMembership();
        // Program validates these settings before the test host can apply UseSetting.
        Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
        Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
    }

    public void SetLearnerMembership()
    {
        MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                { Content = System.Net.Http.Json.JsonContent.Create(new { isTeacher = false }) });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("TeacherPortal").ConfigurePrimaryHttpMessageHandler(() => MockTeacherHandler.Object);
            services.AddHttpClient("IdentityService")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.AddHttpClient("IdentitySmsActions")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.RemoveAll(typeof(IStudentHttpClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(IMistakeHttpClient));
            services.AddSingleton(MockMistakeClient.Object);

            // Replace IStudentInfoFetcher while retaining a fallback to the real mapping logic.
            var mockFetcher = new Mock<IStudentInfoFetcher>();
            mockFetcher.Setup(f => f.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns<string, CancellationToken>(async (userId, ct) =>
                {
                    FetcherRequestedAccountIds.Add(userId);

                    if (AllowedStudents != null) return AllowedStudents;
                    var studentFetcherException = StudentFetcherException;
                    if (studentFetcherException != null) throw studentFetcherException;
                    var loggerFactory = services.BuildServiceProvider().GetService<ILoggerFactory>();
                    var logger = loggerFactory?.CreateLogger<StudentInfoFetcher>() ?? NullLogger<StudentInfoFetcher>.Instance;
                    var realFetcher = new StudentInfoFetcher(MockStudentClient.Object, logger);
                    return await realFetcher.FetchAsync(userId, ct);
                });
            mockFetcher.Setup(f => f.FetchStrictAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns<string, CancellationToken>((id, ct) =>
                {
                    FetcherRequestedAccountIds.Add(id);
                    if (StudentFetcherException != null) return Task.FromException<List<StudentInfo>>(StudentFetcherException);
                    if (AllowedStudents != null) return Task.FromResult(AllowedStudents);
                    return new StudentInfoFetcher(MockStudentClient.Object, NullLogger<StudentInfoFetcher>.Instance)
                        .FetchStrictAsync(id, ct);
                });
            services.RemoveAll(typeof(IStudentInfoFetcher));
            services.AddSingleton(mockFetcher.Object);

            // Replace the HomeworkService handler so tests can inspect outbound requests.
            services.RemoveAll(typeof(Microsoft.Extensions.DependencyInjection.IHttpClientBuilder));
            services.AddHttpClient("HomeworkService")
                .ConfigurePrimaryHttpMessageHandler(() => HomeworkHandler);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        });
    }
}

/// <summary>
/// In-memory HomeworkService handler that records requests and returns a configured response.
/// </summary>
public class FakeHomeworkHandler : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = new();

    /// <summary>Configured downstream response.</summary>
    public HttpResponseMessage NextResponse { get; set; } = new(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent("{\"success\":true}"),
    };

    /// <summary>
    /// Optional per-request responder. When it returns a response, that response is used instead of
    /// <see cref="NextResponse"/>; it may also throw to simulate a transport failure. The request is
    /// recorded before the responder runs.
    /// </summary>
    public Func<HttpRequestMessage, HttpResponseMessage?>? Responder { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Clone the request so the test can inspect it after the client disposes it.
        var cloned = new HttpRequestMessage(request.Method, request.RequestUri);
        if (request.Content != null)
        {
            var body = request.Content.ReadAsStringAsync(cancellationToken).Result;
            cloned.Content = new StringContent(body);
            if (request.Content.Headers.ContentType != null)
                cloned.Content.Headers.ContentType = request.Content.Headers.ContentType;
        }
        Requests.Add(cloned);
        var configured = Responder?.Invoke(cloned);
        if (configured != null)
            return Task.FromResult(configured);
        var response = new HttpResponseMessage(NextResponse.StatusCode);
        if (NextResponse.Content != null)
        {
            var responseBody = NextResponse.Content.ReadAsStringAsync(cancellationToken).Result;
            response.Content = new StringContent(responseBody, Encoding.UTF8, "application/json");
        }
        return Task.FromResult(response);
    }
}
