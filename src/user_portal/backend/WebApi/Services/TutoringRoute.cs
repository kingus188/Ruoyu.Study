using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Services;

/// <summary>The Portal resolves the student and supplies the account assertion to the private learner API.</summary>
public sealed class TutoringRoute(IConfiguration config)
{
    internal const string Client = "StudentTutoring";
    private readonly Uri? studia = Uri.TryCreate(config["StudentService:Url"] ?? "http://localhost:5005", UriKind.Absolute, out var uri)
        && uri is { Scheme: "http" or "https", UserInfo: "", Query: "", Fragment: "" }
        ? new Uri(uri.AbsoluteUri.TrimEnd('/') + "/") : null;

    internal bool Available => studia != null;

    internal HttpRequestMessage Request(HttpContext context, HttpMethod method, string resource, StudentInfo student)
        => Request(StudentAuthorizationService.GetAccountId(context.User), method, resource, student);

    internal HttpRequestMessage Request(string? account, HttpMethod method, string resource, StudentInfo student)
        => Request(account, method, resource, Guid.ParseExact(student.Id, "D"));

    internal HttpRequestMessage Request(string? account, HttpMethod method, string resource, Guid id)
    {
        var request = new HttpRequestMessage(method, new Uri(studia!, $"api/students/{id:D}/tutoring/{resource}"));
        request.Headers.Add("X-Ruoyu-Account-Id", account);
        return request;
    }
}
