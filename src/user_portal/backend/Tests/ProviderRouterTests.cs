using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using WebApi.Mcp;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed class ProviderRouterTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Audit : ILogger<ProviderRouter>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
            => Lines.Add(format(state, error));
    }

    private sealed class Provider(string key) : IReadProvider
    {
        private static string Policy(string key) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", key + ".v1.json"));
        public ProviderContract Contract { get; } = new(key, new Uri($"https://{key}.invalid/api/mcp"), key + ":ApiKey", Policy(key));
        public bool Offline;
        public bool Drift;
        public bool ScopeUnavailable;
        public int Discoveries;
        public List<string> Students { get; } = [];
        public Action? OnCall;

        public Task<ListToolsResult> DiscoverAsync(ProviderAccess access, CancellationToken ct)
        {
            Discoveries++;
            if (Offline) throw new HttpRequestException("secret-credential");
            var descriptor = JsonNode.Parse(Policy(key))!;
            var tools = descriptor["operations"]!.AsArray().Select(t => new Tool
            {
                Name = t!["name"]!.GetValue<string>(),
                Description = "private-answer",
                InputSchema = Drift ? JsonSerializer.SerializeToElement(new { }) : t["inputSchema"].Deserialize<JsonElement>()
            }).ToList();
            return Task.FromResult(new ListToolsResult
            {
                Tools = tools,
                Meta = new JsonObject { [ProviderContract.MetadataKey] = descriptor }
            });
        }

        public bool Allows(ProviderAccess access, ProviderContract.Operation operation, IDictionary<string, JsonElement>? args) =>
            ScopeUnavailable ? throw new HttpRequestException("private-scope") :
            key == "emenda" || (access.Membership.IsTeacher && access.Grant.StudentId == "learner-a" &&
                (args == null || args["id"].GetGuid() == AllowedItem));

        public Task<CallToolResult> CallAsync(ProviderAccess access, ProviderContract.Operation operation,
            IDictionary<string, JsonElement> arguments, CancellationToken ct)
        {
            Students.Add(access.Grant.StudentId);
            OnCall?.Invoke();
            return Task.FromResult(new CallToolResult { Content = [new TextContentBlock { Text = "private-answer" }] });
        }
    }

    private static readonly Guid AllowedItem = Guid.NewGuid();
    private static ProviderAccess Access(string student, bool teacher = true) =>
        new(new McpGrants.Grant(Guid.NewGuid(), "private-user", student, null,
            ["get_mistake", "sample_get_mistake"], "private-device"), new TeacherMembership(teacher, false),
            "correlation", _ => Task.FromResult(true));

    private static CallToolRequestParams Request(string name, Guid? item = null) => new()
    {
        Name = name, Arguments = new Dictionary<string, JsonElement> { ["id"] = JsonSerializer.SerializeToElement(item ?? AllowedItem) }
    };

    [Fact]
    public void ScopedCopiesCannotChangeAnotherAdaptersSubjectOrToolAccess()
    {
        var original = Access("learner-a");
        var context = original with
        {
            Grant = original.Grant with { Phone = "private-contact" },
            Membership = original.Membership with { Subjects = [4] },
            Exams = Moq.Mock.Of<Ruoyu.Study.MistakeBff.HttpClients.Emenda.IEmendaHttpClient>(),
            ExamSubject = 4, RecheckExamAsync = (_, _) => Task.FromResult(true)
        };
        var other = context.For(new Provider("sample").Contract);
        Assert.Null(other.Grant.Phone);
        Assert.Null(other.Exams);
        Assert.Null(other.ExamSubject);
        Assert.Null(other.RecheckExamAsync);
        other.Grant.Tools[0] = "mistake_summary";
        other.Membership.Subjects[0] = 5;
        var reader = context.For(new Provider("emenda").Contract);
        Assert.Equal("get_mistake", Assert.Single(reader.Grant.Tools));
        Assert.Equal(4, Assert.Single(reader.Membership.Subjects));
        Assert.Equal(4, reader.ExamSubject);
        Assert.NotNull(reader.RecheckExamAsync);
        Assert.Equal("sample_get_mistake", context.Grant.Tools[1]);
    }

    [Fact]
    public async Task ScopeAndRevocationAreCheckedIndependentlyOfMetadataAsync()
    {
        var clock = new Clock();
        var audit = new Audit();
        var emenda = new Provider("emenda");
        var sample = new Provider("sample");
        var router = new ProviderRouter([emenda, sample], clock, audit);
        var a = Access("learner-a");
        var b = Access("learner-b");
        var reader = Access("learner-a", false);
        var both = await router.ListAsync(a, [], null, default);
        Assert.Equal(2, both.Tools.Count);
        Assert.All(both.Tools, t => Assert.Null(t.Description));
        foreach (var other in new[] { b, reader })
        {
            Assert.Equal("get_mistake", Assert.Single((await router.ListAsync(other, [], null, default)).Tools).Name);
            Assert.True((await router.InvokeAsync(other, Request("sample_get_mistake"), default)).IsError);
        }
        Assert.True((await router.InvokeAsync(a, Request("sample_get_mistake", Guid.NewGuid()), default)).IsError);
        Assert.True((await router.InvokeAsync(a, Request("emenda_get_mistake"), default)).IsError);
        Assert.True((await router.InvokeAsync(a, Request("private-answer"), default)).IsError);
        Assert.Empty(sample.Students);
        foreach (var user in new[] { a, b })
            Assert.False((await router.InvokeAsync(user, Request("get_mistake"), default)).IsError is true);
        Assert.Equal(new[] { "learner-a", "learner-b" }, emenda.Students);
        Assert.Equal(1, emenda.Discoveries);
        var valid = true;
        var expiring = a with { StillGrantedAsync = _ => Task.FromResult(valid) };
        sample.OnCall = () => valid = false;
        Assert.True((await router.InvokeAsync(expiring, Request("sample_get_mistake"), default)).IsError);
        Assert.True((await router.InvokeAsync(expiring, Request("sample_get_mistake"), default)).IsError);
        Assert.Single(sample.Students);
        await Assert.ThrowsAsync<McpException>(() => router.ListAsync(a, [], "stale", default));
        await Assert.ThrowsAsync<McpException>(() => router.ListAsync(expiring, [], null, default));
        Assert.NotEmpty(audit.Lines);
        Assert.DoesNotContain(audit.Lines, s => s.Contains("private-") || s.Contains("learner-"));
    }

    [Fact]
    public async Task PermissionLookupFailureHidesOnlyThatProviderAsync()
    {
        var audit = new Audit();
        var failed = new Provider("sample") { ScopeUnavailable = true };
        var router = new ProviderRouter([failed, new Provider("emenda")], new Clock(), audit);
        var access = Access("learner-a");
        Assert.Equal("get_mistake", Assert.Single((await router.ListAsync(access, [], null, default)).Tools).Name);
        Assert.True((await router.InvokeAsync(access, Request("sample_get_mistake"), default)).IsError);
        Assert.Empty(failed.Students);
        Assert.DoesNotContain(audit.Lines, s => s.Contains("private-scope"));
    }

    [Fact]
    public async Task FailedRefreshNeverResurrectsAnExpiredOrInvalidSnapshotAsync()
    {
        var clock = new Clock();
        var audit = new Audit();
        var first = new Provider("emenda");
        var other = new Provider("sample");
        var router = new ProviderRouter([first, other], clock, audit);
        var access = Access("learner-a");
        Assert.Equal(2, (await router.ListAsync(access, [], null, default)).Tools.Count);
        clock.Now = clock.Now.AddMinutes(3);
        first.Offline = true;
        Assert.Equal("sample_get_mistake", Assert.Single((await router.ListAsync(access, [], null, default)).Tools).Name);
        Assert.True((await router.InvokeAsync(access, Request("get_mistake"), default)).IsError);
        Assert.False((await router.InvokeAsync(access, Request("sample_get_mistake"), default)).IsError is true);
        first.Offline = false;
        first.Drift = true;
        Assert.True((await router.InvokeAsync(access, Request("get_mistake"), default)).IsError);
        Assert.Empty(first.Students);
        first.Drift = false;
        Assert.False((await router.InvokeAsync(access, Request("get_mistake"), default)).IsError is true);
        Assert.Single(first.Students);
        Assert.DoesNotContain(audit.Lines, s => s.Contains("secret-credential") || s.Contains("private-answer"));
    }
}
