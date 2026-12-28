using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Mcp;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed partial class McpGatewayTests
{
    private static void Login(HttpClient http, string owner)
    {
        var jwt = new JwtSecurityToken(claims: [new Claim("sub", owner)], expires: DateTime.UtcNow.AddHours(1));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DeviceConsentIsSingleUseScopedAndRevocableAsync(bool teacherWithoutStudentAccess, bool discovery)
    {
        var paths = new ConcurrentBag<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter.Name == "Ruoyu.Study.Mcp" && instrument.Name == "ruoyu.mcp.compatibility")
                current.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            paths.Add(value == 1 && tags.Length == 1 && tags[0].Key == "path" ? (string)tags[0].Value! : "invalid"));
        listener.Start();
        using var directory = new TempDirectory();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = "student-a", Name = "Learner A" }] };
        if (teacherWithoutStudentAccess)
        {
            fixture.MockTeacherHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
                    { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = false }) });
        }
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(discovery);
        bool skills = discovery && !teacherWithoutStudentAccess;
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            services.AddSingleton(signing.Options);
            if (skills && upstream.Package.Policy.Name == "emenda-exercise") services.AddSingleton(upstream.Package.Policy);
            services.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            services.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["MistakeService:ApiKey"] = "fixture-key";
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Mcp:ProviderDiscovery"] = discovery.ToString();
        factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Mcp:Skills"] = skills.ToString();
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        using var anonymous = await agent.PostAsJsonAsync("/mcp", new { }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.True(anonymous.Headers.CacheControl?.NoStore);
        using var started = await agent.PostAsync("/api/mcp/device", null, ct);
        var pair = await started.Content.ReadFromJsonAsync<JsonElement>(ct);
        var code = pair.GetProperty("code").GetString();
        var device = pair.GetProperty("device").GetString();
        Task<HttpResponseMessage> RedeemAsync() => agent.PostAsJsonAsync("/api/mcp/token", new { code, device }, ct);
        Assert.Equal(HttpStatusCode.Accepted, (await RedeemAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await human.GetAsync("/api/mcp/students", ct)).StatusCode);
        Login(human, "owner");
        if (teacherWithoutStudentAccess)
        {
            using var homework = await human.GetAsync("/api/homework?studentId=student-a", ct);
            Assert.Equal(HttpStatusCode.Forbidden, homework.StatusCode);
            var profile = await human.GetFromJsonAsync<JsonElement>("/api/auth/me", ct);
            Assert.Empty(profile.GetProperty("students").EnumerateArray());
        }
        using var choices = await human.GetAsync("/api/mcp/students", ct);
        Assert.True(choices.Headers.CacheControl?.NoStore);
        var linked = Assert.Single((await choices.Content.ReadFromJsonAsync<JsonElement>(ct)).EnumerateArray());
        Assert.Equal("student-a", linked.GetProperty("id").GetString());
        Assert.Equal("Learner A", linked.GetProperty("name").GetString());
        Assert.Equal(2, linked.EnumerateObject().Count());
        Assert.Equal("owner", Assert.Single(fixture.FetcherRequestedAccountIds));
        var tools = new[] { "mistake_summary", "get_mistake_image" };
        Task<HttpResponseMessage> ApproveAsync(string studentId) => human.PostAsJsonAsync("/api/mcp/approve", new { code, studentId, tools }, ct);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApproveAsync("student-b")).StatusCode);
        using var approval = await ApproveAsync("student-a");
        var id = (await approval.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await ApproveAsync("student-a")).StatusCode);
        using var issued = await RedeemAsync();
        var token = (await issued.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RedeemAsync()).StatusCode);
        var restored = new McpGrants(new FutureClock(), directory.Path);
        Assert.Equal(id, (await restored.FindAsync(token!, ct))?.Id);
        Assert.DoesNotContain(token!, await File.ReadAllTextAsync(Path.Combine(directory.Path, "grants.json"), ct));
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        agent.DefaultRequestHeaders.Add("Origin", "https://browser.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        agent.DefaultRequestHeaders.Remove("Origin");
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        };
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent), cancellationToken: ct);
        Assert.Equal("ruoyu", client.ServerInfo.Name);
        var listed = await client.ListToolsAsync(cancellationToken: ct);
        var expected = skills ? tools.Concat(SkillDirectory.Fallback.Select(t => t.Name)) : tools;
        Assert.Equal(expected.Order(), listed.Select(t => t.Name).Order());
        Assert.All(listed, tool => Assert.DoesNotContain("studentId", tool.JsonSchema.ToString()));
        Assert.True((await client.CallToolAsync("list_linked_students", cancellationToken: ct)).IsError);
        if (skills)
        {
            var unsupported = await SkillFixture.NativeAsync(agent, "server/discover", null, ct, version: "2099-01-01");
            Assert.Equal(-32022, unsupported.GetProperty("error").GetProperty("code").GetInt32());
            await upstream.Package.CompareAsync(agent, client, ct);
            Assert.Contains("UnsupportedVersion", paths);
            Assert.Contains("Native", paths);
            Assert.Contains("SkillTool", paths);
        }
        Assert.Contains(discovery ? "GatewayList" : "LegacyList", paths);
        Assert.All(paths, value => Assert.Contains(value, Enum.GetNames<ProviderRouter.ClientPath>()));
        var requests = upstream.Requests;
        Assert.Equal(discovery, requests > 0);
        Assert.True((await client.CallToolAsync("list_mistakes", cancellationToken: ct)).IsError);
        if (discovery)
        {
            var injected = new Dictionary<string, object?> { ["studentId"] = "student-b" };
            Assert.True((await client.CallToolAsync("mistake_summary", injected, cancellationToken: ct)).IsError);
            Assert.True((await client.CallToolAsync("emenda_mistake_summary", cancellationToken: ct)).IsError);
        }
        Assert.Equal(requests, upstream.Requests);
        var summary = await client.CallToolAsync("mistake_summary", cancellationToken: ct);
        Assert.Equal("first", Assert.IsType<TextContentBlock>(Assert.Single(summary.Content)).Text);
        var item = Guid.NewGuid();
        var image = await client.CallToolAsync("get_mistake_image", new Dictionary<string, object?> { ["id"] = item, ["index"] = 2 }, cancellationToken: ct);
        Assert.IsType<ImageContentBlock>(Assert.Single(image.Content));
        Assert.Equal(item, upstream.ImageId);
        using var reconnect = await agent.PostAsync("/api/mcp/device", null, ct);
        var second = await reconnect.Content.ReadFromJsonAsync<JsonElement>(ct);
        code = second.GetProperty("code").GetString();
        device = second.GetProperty("device").GetString();
        var replacement = new { code, studentId = "student-a", tools, replaceGrantId = id };
        var wider = new { code, allStudents = true, tools, replaceGrantId = id };
        Assert.Equal(HttpStatusCode.Conflict, (await human.PostAsJsonAsync("/api/mcp/approve", wider, ct)).StatusCode);
        Login(human, "other");
        Assert.Equal(HttpStatusCode.Conflict, (await human.PostAsJsonAsync("/api/mcp/approve", replacement, ct)).StatusCode);
        Login(human, "owner");
        Assert.Equal(HttpStatusCode.OK, (await human.PostAsJsonAsync("/api/mcp/approve", replacement, ct)).StatusCode);
        using var reissued = await RedeemAsync();
        var result = await reissued.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(id, result.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        token = result.GetProperty("token").GetString();
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        fixture.AllowedStudents = [];
        var remaining = await human.GetFromJsonAsync<JsonElement>("/api/mcp/students", ct);
        Assert.Empty(remaining.EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
        fixture.StudentFetcherException = new HttpRequestException("Mapping service unavailable");
        using var unavailable = await human.GetAsync("/api/mcp/students", ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        var path = "/api/mcp/grants/" + id;
        Login(human, "other");
        Assert.Equal(HttpStatusCode.NotFound, (await human.DeleteAsync(path, ct)).StatusCode);
        Login(human, "owner");
        var listing = await human.GetStringAsync("/api/mcp/grants", ct);
        Assert.Contains(id.ToString(), listing);
        Assert.DoesNotContain(token!, listing);
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync(path, ct)).StatusCode);
        Assert.Null(await new McpGrants(TimeProvider.System, directory.Path).FindAsync(token!, ct));
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { }, ct)).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AccountConsentResolvesCurrentStudentsPerCallAsync(bool discovery)
    {
        using var directory = new TempDirectory();
        var first = new StudentInfo { Id = "student-a", Name = "A" };
        var second = new StudentInfo { Id = "student-b", Name = "B" };
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [] };
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(discovery);
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            services.AddSingleton(signing.Options);
            services.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            services.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["Mcp:ProviderDiscovery"] = discovery.ToString();
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        Login(human, "owner");
        using var started = await agent.PostAsync("/api/mcp/device", null);
        var pair = await started.Content.ReadFromJsonAsync<JsonElement>();
        var code = pair.GetProperty("code");
        string[] tools = ["get_student_profile", "mistake_summary"];
        var approval = new { code, allStudents = true, tools };
        const string approve = "/api/mcp/approve";
        Assert.Equal(HttpStatusCode.Forbidden, (await human.PostAsJsonAsync(approve, approval)).StatusCode);
        fixture.AllowedStudents = [first, second];
        Assert.Equal(HttpStatusCode.BadRequest, (await human.PostAsJsonAsync(approve, new { code, tools })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await human.PostAsJsonAsync(approve,
            new { code, tools, allStudents = true, studentId = first.Id })).StatusCode);
        (await human.PostAsJsonAsync(approve, approval)).EnsureSuccessStatusCode();
        var listing = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants");
        Assert.True(Assert.Single(listing.GetProperty("grants").EnumerateArray()).GetProperty("allStudents").GetBoolean());
        using var redeemed = await agent.PostAsJsonAsync("/api/mcp/token", pair);
        var issued = await redeemed.Content.ReadFromJsonAsync<JsonElement>();
        var token = issued.GetProperty("token").GetString()!;
        Assert.True((await new McpGrants(TimeProvider.System, directory.Path).FindAsync(token, default))?.AllStudents);
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        };
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent));
        var listed = await client.ListToolsAsync();
        Assert.Equal(issued.GetProperty("tools").EnumerateArray().Select(t => t.GetString()).Order(), listed.Select(t => t.Name).Order());
        foreach (var tool in listed.Where(t => tools.Contains(t.Name)))
            Assert.Contains(tool.JsonSchema.GetProperty("required").EnumerateArray(), f => f.ValueEquals("studentId"));

        static JsonElement Read(CallToolResult result)
        {
            Assert.False(result.IsError is true);
            return JsonSerializer.Deserialize<JsonElement>(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        }
        const string profile = "get_student_profile";
        const string roster = "list_linked_students";
        var names = Read(await client.CallToolAsync(roster));
        Assert.Equal(new[] { "A", "B" }, names.EnumerateArray().Select(s => s.GetProperty("name").GetString()));
        Assert.All(names.EnumerateArray(), item => Assert.Equal(2, item.EnumerateObject().Count()));
        Assert.True((await client.CallToolAsync(profile)).IsError);
        var target = new Dictionary<string, object?> { ["studentId"] = second.Id };
        Assert.Equal("B", Read(await client.CallToolAsync(profile, target)).GetProperty("name").GetString());
        Assert.True((await client.CallToolAsync("list_uploads", target)).IsError);
        var attempts = upstream.Requests;
        Assert.True((await client.CallToolAsync("mistake_summary")).IsError);
        Assert.True((await client.CallToolAsync("mistake_summary", new Dictionary<string, object?> { ["studentId"] = "outside" })).IsError);
        Assert.Equal(attempts, upstream.Requests);
        upstream.Student = second.Id;
        Assert.False((await client.CallToolAsync("mistake_summary", target)).IsError is true);
        if (discovery)
        {
            config["Mcp:Skills"] = "true";
            upstream.Student = first.Id;
            var catalog = await SkillFixture.NativeAsync(agent, "tools/list", null, default);
            Assert.Contains(catalog.GetProperty("result").GetProperty("tools").EnumerateArray(),
                t => t.GetProperty("name").ValueEquals(roster));
            upstream.Student = second.Id;
            var call = new CallToolRequestParams { Name = "mistake_summary",
                Arguments = new Dictionary<string, JsonElement> { ["studentId"] = JsonSerializer.SerializeToElement(second.Id) } };
            var response = await SkillFixture.NativeAsync(agent, "tools/call", null, default, call: call);
            Assert.Equal("first", response.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());
        }
        fixture.AllowedStudents = [first];
        Assert.True((await client.CallToolAsync(profile, target)).IsError);
        Assert.Equal("A", Read(await client.CallToolAsync(profile)).GetProperty("name").GetString());
        fixture.AllowedStudents = [first, new() { Id = "student-c", Name = "C" }];
        target["studentId"] = "student-c";
        Assert.Equal("C", Read(await client.CallToolAsync(profile, target)).GetProperty("name").GetString());
        fixture.AllowedStudents = [];
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ExamGrantsRequireSeparateConsentAndCurrentSubjectForEveryPartAsync(bool rehearseRollback, bool allStudents)
    {
        using var directory = new TempDirectory();
        var owner = Guid.NewGuid();
        var learner = Guid.NewGuid();
        var exam = Guid.NewGuid();
        int[] subjects = [];
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = learner.ToString(), Name = "Learner" }] };
        fixture.MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = false, subjects }) });
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(true) { Student = learner.ToString(), Actor = owner };
        var exams = new Mock<IEmendaHttpClient>();
        var current = 2;
        exams.Setup(c => c.CollectionAsync(learner, HttpMethod.Get, $"exams/{exam}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(
                new { data = new { id = exam, subject = current } }), "application/json"));
        using var factory = fixture.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            s.AddSingleton(signing.Options);
            s.AddSingleton(exams.Object);
            s.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            s.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["Mcp:ProviderDiscovery"] = "true";
        config["Mcp:ExamOperations"] = "true";
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        Login(human, owner.ToString());
        using var started = await agent.PostAsync("/api/mcp/device", null);
        var pair = await started.Content.ReadFromJsonAsync<JsonElement>();
        const string tool = "emenda_save_exam_report";
        const string legacy = "mistake_summary";
        string[] tools = rehearseRollback ? [tool, legacy] : [tool];
        var approval = new { code = pair.GetProperty("code"), studentId = allStudents ? null : learner.ToString(), allStudents, tools };
        Assert.Equal(HttpStatusCode.Forbidden, (await human.PostAsJsonAsync("/api/mcp/approve", approval)).StatusCode);
        subjects = [2];
        if (rehearseRollback)
        {
            config["Mcp:ExamOperations"] = "false";
            var before = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants");
            Assert.Empty(before.GetProperty("examOperations").EnumerateArray());
            config["Mcp:ExamOperations"] = "true";
        }
        var choices = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants");
        Assert.Contains(choices.GetProperty("examOperations").EnumerateArray(),
            op => op.GetProperty("name").ValueEquals(tool) && op.GetProperty("writes").GetBoolean());
        var issued = await human.PostAsJsonAsync("/api/mcp/approve", approval);
        issued.EnsureSuccessStatusCode();
        var grant = (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var token = await agent.PostAsJsonAsync("/api/mcp/token", pair);
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        };
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent));
        var expected = allStudents ? tools.Append("list_linked_students") : tools;
        Assert.Equal(expected.Order(), (await client.ListToolsAsync()).Select(t => t.Name).Order());
        var requestId = Guid.NewGuid();
        if (allStudents)
        {
            fixture.AllowedStudents.Insert(0, new StudentInfo { Id = Guid.NewGuid().ToString(), Name = "Other" });
            var ambiguous = new Dictionary<string, object?> { ["requestId"] = requestId, ["examId"] = exam, ["payload"] = "{}" };
            Assert.True((await client.CallToolAsync(tool, ambiguous)).IsError);
        }
        ValueTask<CallToolResult> Call(string payload, string name = tool)
        {
            var args = new Dictionary<string, object?> { ["requestId"] = requestId, ["examId"] = exam, ["payload"] = payload };
            if (allStudents) args["studentId"] = learner;
            return client.CallToolAsync(name, args);
        }
        Assert.True((await Call("""{"author":{"actor":"other"}}""")).IsError);
        Assert.True((await Call("""{"studentId":"another"}""")).IsError);
        Assert.True((await Call("{}", "emenda_publish_exam_report")).IsError);
        Assert.Empty(upstream.Delegations);
        const string part = """{"stage":"part","index":1}""";
        Assert.False((await Call(part)).IsError is true);
        Assert.False((await Call(part)).IsError is true);
        Assert.Equal(2, upstream.Delegations.Count);
        Assert.NotEqual(upstream.Delegations[0], upstream.Delegations[1]);
        foreach (var value in upstream.Delegations)
            Assert.StartsWith($"v1.{grant}.{owner}.{exam}.2.{requestId}.", value);
        current = 3;
        Assert.True((await Call(part)).IsError);
        current = 2;
        subjects = [3];
        Assert.True((await Call("""{"stage":"receipt"}""")).IsError);
        subjects = [2];
        upstream.Fail = true;
        Assert.True((await Call(part)).IsError);
        upstream.Fail = false;
        if (rehearseRollback)
        {
            config["Mcp:ExamOperations"] = "false";
            Assert.Equal(legacy, Assert.Single(await client.ListToolsAsync()).Name);
            Assert.True((await Call(part)).IsError);
            Assert.Equal(2, upstream.Delegations.Count);
            Assert.False((await client.CallToolAsync(legacy)).IsError is true);
            config["Mcp:ProviderDiscovery"] = "false";
            upstream.LegacyOnly = true;
            Assert.Equal(legacy, Assert.Single(await client.ListToolsAsync()).Name);
            Assert.Equal("first", Assert.IsType<TextContentBlock>(Assert.Single((await client.CallToolAsync(legacy)).Content)).Text);
            Assert.Equal(2, upstream.Delegations.Count);
            Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{grant}")).StatusCode);
            return;
        }
        upstream.AfterCall = () => current = 3;
        Assert.True((await Call(part)).IsError);
        current = 2;
        upstream.AfterCall = () => subjects = [];
        Assert.True((await Call(part)).IsError);
        var remaining = await client.ListToolsAsync();
        if (allStudents) Assert.Equal("list_linked_students", Assert.Single(remaining).Name);
        else Assert.Empty(remaining);
        Assert.Equal(4, upstream.Delegations.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{grant}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task LearnerQueriesUseOnlyApprovedToolsAndTheSelectedStudentAsync(bool enableProviders, bool discovery)
    {
        using var directory = new TempDirectory();
        var student = Guid.NewGuid();
        var other = Guid.NewGuid();
        using var fixture = new CustomWebApplicationFactory
        {
            AllowedStudents = [new() { Id = student.ToString(), Name = "A" }, new() { Id = other.ToString(), Name = "B" }]
        };
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        var exams = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        var exam = Guid.NewGuid();
        exams.Setup(x => x.CollectionAsync(student, HttpMethod.Get, $"exams/{exam}/pages/1", null, true,
            It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaCollectionResponse([1, 2, 3], "image/jpeg"));
        exams.Setup(x => x.CollectionAsync(student, HttpMethod.Get, $"exams/{exam:D}", null, false,
            It.IsAny<CancellationToken>())).ReturnsAsync(new EmendaCollectionResponse(
                JsonSerializer.SerializeToUtf8Bytes(new { data = new { id = exam, subject = 1 } }), "application/json"));
        exams.Setup(x => x.ReportAsync(It.Is<ExamReportCall>(r => r.Exam == exam && r.Student == student &&
            r.Teacher == null && r.Action == ExamReportAction.Published), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmendaCollectionResponse("{}"u8.ToArray(), "application/json"));
        exams.Setup(x => x.ListJobsAsync(student.ToString(), 1, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var downstream = QueryProvider(student, other, exam);
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            services.AddSingleton(enableProviders ? signing.Options : new EmendaServiceOptions());
            services.AddSingleton(new AiTutorOptions(enableProviders ? "https://tutor.test" : null));
            services.AddSingleton(exams.Object);
            foreach (var name in new[] { "StudentVocabulary", "Repractice", "AnalysisArchive", "StudentListeningCalendar", "AiTutor", TutoringRoute.Client })
                services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => downstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["Mcp:ProviderDiscovery"] = discovery.ToString();
        config["Mcp:Skills"] = discovery.ToString();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["AnalysisArchive:PortalKey"] = enableProviders ? new string('a', 32) : null;
        config["Repractice:PortalKey"] = enableProviders ? new string('b', 32) : null;
        using var human = factory.CreateClient();
        using var agent = factory.CreateClient();
        Login(human, "owner");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        await using var client = await PairForQueriesAsync(human, agent, student, other, enableProviders, ct);

        async Task<ContentBlock> ReadAsync(string name, Dictionary<string, object?>? args = null)
        {
            var result = await client.CallToolAsync(name, args, cancellationToken: ct);
            Assert.False(result.IsError == true, name + " " + result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text);
            return Assert.Single(result.Content);
        }
        var profile = Assert.IsType<TextContentBlock>(await ReadAsync("get_student_profile"));
        Assert.Equal("A", JsonSerializer.Deserialize<JsonElement>(profile.Text).GetProperty("name").GetString());
        Assert.True((await client.CallToolAsync("list_homework",
            new Dictionary<string, object?> { ["StudentId"] = other }, cancellationToken: ct)).IsError);
        Assert.True((await client.CallToolAsync("list_homework",
            new Dictionary<string, object?> { ["page"] = 0 }, cancellationToken: ct)).IsError);
        Assert.Empty(fixture.HomeworkHandler.Requests);
        await ReadAsync("list_homework", new() { ["from"] = "2025-01-01", ["to"] = "2025-01-03", ["page"] = 2 });
        var request = Assert.Single(fixture.HomeworkHandler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri!.Query);
        Assert.Equal(student.ToString(), Assert.Single(query["studentId"]));
        Assert.Equal("2", Assert.Single(query["page"]));
        Assert.StartsWith("2025-01-04T00:00:00", Assert.Single(query["createdBefore"]));
        if (!enableProviders)
        {
            Assert.True((await client.CallToolAsync("get_vocabulary_plan", cancellationToken: ct)).IsError);
            Assert.Empty(downstream.Requests);
            return;
        }

        await ReadAsync("get_vocabulary_plan");
        Assert.Equal($"/api/vocabulary/students/{student}/plan", downstream.Requests.Last().RequestUri!.AbsolutePath);
        await ReadAsync("get_notebook_summary");
        Assert.Equal($"/api/vocabulary/students/{student}/notebook/summary", downstream.Requests.Last().RequestUri!.AbsolutePath);
        await ReadAsync("check_notebook_membership", new()
        {
            ["keys"] = new[] { new { wordKey = "book", meaningKey = "noun" } }
        });
        Assert.Equal(HttpMethod.Post, downstream.Requests.Last().Method);
        Assert.Equal($"/api/vocabulary/students/{student}/notebook/membership", downstream.Requests.Last().RequestUri!.AbsolutePath);
        Assert.True((await client.CallToolAsync("get_vocabulary_plan_stats",
            new Dictionary<string, object?> { ["planIds"] = new[] { exam } }, cancellationToken: ct)).IsError);
        Assert.Equal("/api/vocabulary/plans/batch-get", downstream.Requests.Last().RequestUri!.AbsolutePath);
        await ReadAsync("get_listening_calendar", new() { ["month"] = "2026-01" });
        await ReadAsync("list_tutor_conversations");
        Assert.Equal($"/api/students/{student}/tutoring/conversations", downstream.Requests.Last().RequestUri!.AbsolutePath);
        await ReadAsync("list_analysis_reports");
        await ReadAsync("list_practice_tasks");
        var forwarded = await downstream.Requests.Last().Content!.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(student, forwarded.GetProperty("studentId").GetGuid());
        Assert.False(forwarded.GetProperty("teacher").GetBoolean());
        var preview = await client.CallToolAsync("get_practice_preview_page",
            new Dictionary<string, object?> { ["id"] = exam, ["page"] = 1 }, cancellationToken: ct);
        Assert.Collection(preview.Content,
            text => Assert.DoesNotContain("base64", Assert.IsType<TextContentBlock>(text).Text),
            image => Assert.IsType<ImageContentBlock>(image));
        await ReadAsync("list_extractions");
        await ReadAsync("get_published_exam_report", new() { ["id"] = exam });
        Assert.IsType<ImageContentBlock>(await ReadAsync("get_exam_page", new() { ["id"] = exam, ["position"] = 1 }));
        fixture.HomeworkHandler.Responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("%PDF-1.7", System.Text.Encoding.UTF8, "application/pdf") };
        var pdf = Assert.IsType<EmbeddedResourceBlock>(await ReadAsync("get_homework_worksheet", new() { ["id"] = exam }));
        Assert.Equal("application/pdf", pdf.Resource.MimeType);
        fixture.HomeworkHandler.Responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = JsonContent.Create(new { success = true, data = new { studentId = other } }) };
        Assert.True((await client.CallToolAsync("get_homework",
            new Dictionary<string, object?> { ["id"] = exam }, cancellationToken: ct)).IsError);
        fixture.HomeworkHandler.Responder = _ => new HttpResponseMessage(HttpStatusCode.Forbidden)
            { Content = new StringContent("private service diagnostic") };
        var denied = await client.CallToolAsync("get_homework", new Dictionary<string, object?> { ["id"] = exam }, cancellationToken: ct);
        Assert.True(denied.IsError);
        Assert.DoesNotContain("private", Assert.IsType<TextContentBlock>(Assert.Single(denied.Content)).Text);
        config["AnalysisArchive:PortalKey"] = null;
        Assert.DoesNotContain(await client.ListToolsAsync(cancellationToken: ct), t => t.Name == "list_analysis_reports");
        Assert.True((await client.CallToolAsync("list_analysis_reports", cancellationToken: ct)).IsError);
    }

    private static FakeHomeworkHandler QueryProvider(Guid student, Guid other, Guid exam) => new()
    {
        Responder = request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create<object>(request.RequestUri!.AbsolutePath switch
            {
                var path when path == $"/api/students/{student}/tutoring/conversations" => Array.Empty<object>(),
                "/internal/repractice/tasks" => Array.Empty<object>(),
                "/internal/repractice/preview-page" => new { image = "data:image/png;base64,AQID" },
                "/api/vocabulary/plans/batch-get" => new { success = true, data = new
                {
                    plans = new[] { new { id = exam, studentId = other } }
                } },
                "/api/textbook-audio/listening-calendar" => new { success = true, data = new
                {
                    studentId = student, today = "2026-01-02", trackingFrom = "2026-01-01",
                    month = "2026-01", days = Array.Empty<object>()
                } },
                var path when path.EndsWith("/analysis-reports") => new { studentId = student, items = Array.Empty<object>() },
                _ => new { success = true, data = new { total = 7 } }
            })
        }
    };

    private static async Task<McpClient> PairForQueriesAsync(HttpClient human, HttpClient agent, Guid student,
        Guid other, bool enableProviders, CancellationToken ct)
    {
        var catalog = await human.GetFromJsonAsync<JsonElement>("/api/mcp/grants", ct);
        var available = catalog.GetProperty("tools").EnumerateArray().Where(t => t.GetProperty("available").GetBoolean())
            .Select(t => t.GetProperty("name").GetString()!).ToArray();
        Assert.Equal(enableProviders, available.Contains("mistake_summary"));
        Assert.Equal(enableProviders, available.Contains("list_analysis_reports"));
        Assert.Contains("list_homework", available);
        using var start = await agent.PostAsync("/api/mcp/device", null, ct);
        var pair = await start.Content.ReadFromJsonAsync<JsonElement>(ct);
        var code = pair.GetProperty("code").GetString();
        Task<HttpResponseMessage> ApproveAsync(string[] tools) =>
            human.PostAsJsonAsync("/api/mcp/approve", new { code, studentId = student, tools }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApproveAsync(["submit_homework"])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApproveAsync(["list_homework", "list_homework"])).StatusCode);
        if (!enableProviders)
            Assert.Equal(HttpStatusCode.BadRequest, (await ApproveAsync(["mistake_summary"])).StatusCode);
        string[] selected = enableProviders ? available : ["list_homework", "get_student_profile"];
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(selected)).StatusCode);
        using var issued = await agent.PostAsJsonAsync("/api/mcp/token", new { code, device = pair.GetProperty("device") }, ct);
        var token = (await issued.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetString();
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(agent.BaseAddress!, "/mcp?studentId=" + other), TransportMode = HttpTransportMode.StreamableHttp
        };
        var client = await McpClient.CreateAsync(new HttpClientTransport(options, agent), cancellationToken: ct);
        var listed = await client.ListToolsAsync(cancellationToken: ct);
        Assert.Equal(selected.Order(), listed.Select(t => t.Name).Order());
        Assert.All(listed, tool =>
        {
            Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
            Assert.False(tool.ProtocolTool.Annotations?.DestructiveHint);
            Assert.DoesNotContain("studentId", tool.JsonSchema.ToString(), StringComparison.OrdinalIgnoreCase);
        });
        return client;
    }

    private sealed class FutureClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddYears(10);
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory().FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }

    private sealed class EmendaHandler(bool discovery) : HttpMessageHandler
    {
        public bool LegacyOnly { get; set; } = !discovery;
        public string Student { get; set; } = "student-a";
        public Guid? Actor { get; init; }
        public List<string> Delegations { get; } = [];
        public Action? AfterCall { get; set; }
        public bool Fail { get; set; }
        public SkillFixture Package { get; } = new();
        public ExamScenario? Paper { get; set; }
        public int Requests;
        public Guid ImageId { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            Assert.Equal("https://emenda.test/api/mcp", request.RequestUri?.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.True(request.Headers.Contains("X-Emenda-Api-Key"));
            var assertion = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.GetValues("X-Emenda-Student-Assertion").Single());
            Assert.Equal(Student, assertion.Subject);
            var operation = LegacyOnly ? null : request.Headers.GetValues("X-Emenda-Mcp-Operation").Single();
            var delegation = request.Headers.TryGetValues("X-Emenda-Mcp-Delegation", out var values) ? values.Single() : null;
            Assert.Equal(delegation != null ? $"mcp-exam:{operation}:{delegation}" :
                LegacyOnly ? "mcp-read" : "mcp-read:" + operation, assertion.Payload["purpose"]);
            Assert.Equal("/api/mcp", assertion.Payload["route"]);
            if (request.Method != HttpMethod.Post) return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
            var rpc = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            if (!rpc.TryGetProperty("id", out var id)) return new HttpResponseMessage(HttpStatusCode.Accepted);
            rpc.TryGetProperty("params", out var parameters);
            object result;
            if (rpc.GetProperty("method").GetString() == "initialize")
            {
                result = new { protocolVersion = parameters.GetProperty("protocolVersion"), capabilities = new { tools = new { }, resources = new { } },
                    serverInfo = new { name = "test-emenda", version = "1" } };
            }
            else if (rpc.GetProperty("method").GetString() == "resources/list")
            {
                Assert.Equal("resources/list", operation);
                result = Paper?.Resources() ?? Package.Resources();
            }
            else if (rpc.GetProperty("method").GetString() == "resources/read")
            {
                Assert.Equal("resources/read", operation);
                var uri = parameters.GetProperty("uri").GetString()!;
                result = Paper?.Read(uri) ?? Package.Read(uri);
            }
            else if (rpc.GetProperty("method").GetString() == "tools/list")
            {
                Assert.Equal("tools/list", operation);
                var policy = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures/emenda.v1.json"), ct);
                var descriptor = JsonSerializer.Deserialize<JsonElement>(Actor != null ? ExamOperations.AppendPolicy(policy) : policy);
                result = new
                {
                    tools = descriptor.GetProperty("operations").EnumerateArray().Select(o =>
                        new { name = o.GetProperty("name"), inputSchema = o.GetProperty("inputSchema") }).ToArray(),
                    _meta = new Dictionary<string, JsonElement> { [ProviderContract.MetadataKey] = descriptor }
                };
            }
            else
            {
                Assert.Equal("tools/call", rpc.GetProperty("method").GetString());
                var name = parameters.GetProperty("name").GetString();
                if (!LegacyOnly) Assert.Equal(name, operation);
                if (Paper != null)
                {
                    Assert.NotNull(delegation);
                    var data = Paper.Call(name!, parameters.GetProperty("arguments"));
                    if (data == null) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    result = new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(new { success = true, data }) } } };
                }
                else if (name == "save_exam_report")
                {
                    if (Fail) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    Assert.NotNull(delegation);
                    Delegations.Add(delegation);
                    AfterCall?.Invoke();
                    result = new { content = new[] { new { type = "text", text = "accepted" } } };
                }
                else if (name == "get_mistake_image")
                {
                    var args = parameters.GetProperty("arguments");
                    ImageId = args.GetProperty("id").GetGuid();
                    Assert.Equal(2, args.GetProperty("index").GetInt32());
                    result = new { content = new[] { new { type = "image", data = "AQID", mimeType = "image/png" } } };
                }
                else
                {
                    Assert.Equal("mistake_summary", name);
                    if (parameters.TryGetProperty("arguments", out var args))
                        Assert.False(args.TryGetProperty("studentId", out _));
                    result = new { content = new[] { new { type = "text", text = "first" } } };
                }
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { jsonrpc = "2.0", id, result }) };
        }
    }
}
