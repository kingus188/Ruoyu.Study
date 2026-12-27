using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moq;
using Moq.Protected;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

public sealed partial class McpGatewayTests
{
    // The real Emenda packages stay in their owning repository. The provider below
    // models evidence and receipts only. Emenda tests validate images and storage.
    private sealed class ExamScenario(int subject)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public int Count => subject == 4 ? 10 : 7;
        public int Pages => subject == 4 ? 14 : 10;
        public int Marks => subject == 4 ? 169 : 120;
        public string Score => subject == 4 ? "101/118" : "58/100";
        public string Answer => subject == 4 ? "0.3 A" : "Ca²⁺(aq) + CO₃²⁻(aq) → CaCO₃(s)";
        public string Guide => subject == 4 ? "physics" : "chemistry";
        private readonly Dictionary<string, string> files = new();
        public object Resources() => new { resources = files.Keys.Select(uri => new { uri, name = uri }) };
        public object Read(string uri) => new { contents = new[] { new { uri, text = files[uri] } } };
        public async Task<SkillPackage> InstallAsync(SkillPackage.Policy policy)
        {
            var root = Environment.GetEnvironmentVariable("RUOYU_TEST_EXAM_PACKAGES");
            if (root != null)
                return await SkillPackage.LoadAsync(policy, async uri =>
                {
                    var text = await File.ReadAllTextAsync(Path.Combine(root, policy.Name, uri[policy.Root.Length..].Split('?')[0]));
                    files.Add(uri, text);
                    return text;
                });

            static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            var entry = $"---\nname: {policy.Name}\ndescription: Synthetic rehearsal.\n---\n\nInspect the final response.";
            var reference = $"# {Guide} · guide 1.0.0\n";
            var manifest = JsonSerializer.Serialize(new
            {
                name = policy.Name, version = policy.Version, minimumProviderVersion = 1, requiredCapabilities = policy.Required,
                files = new[] { new { path = "SKILL.md", sha256 = Hash(entry) },
                    new { path = $"references/{Guide}.md", sha256 = Hash(reference) } }
            });
            policy = policy with { Digest = Hash(manifest) };
            files.Add(policy.Manifest, manifest);
            files.Add(policy.Root + "SKILL.md?sha256=" + Hash(entry), entry);
            files.Add(policy.Root + $"references/{Guide}.md?sha256=" + Hash(reference), reference);
            return await SkillPackage.LoadAsync(policy, uri => Task.FromResult(files[uri]));
        }

        private readonly Guid[] pages = Enumerable.Range(1, subject == 4 ? 14 : 10).Select(_ => Guid.NewGuid()).ToArray();
        private readonly Dictionary<Guid, JsonElement> documents = new();
        private readonly List<JsonElement> pending = [];
        private readonly List<JsonElement> confirmed = [];
        private readonly Dictionary<Guid, object> receipts = new();
        private int version;
        private string? draft, published;

        public object? Call(string name, JsonElement args)
        {
            Assert.Equal(Id, args.GetProperty("examId").GetGuid());
            var request = args.GetProperty("requestId").GetGuid();
            var input = JsonSerializer.Deserialize<JsonElement>(args.GetProperty("payload").GetString()!);
            if (receipts.TryGetValue(request, out var prior)) return prior;
            var exam = new
            {
                id = Id, subject, fingerprint = $"synthetic-{documents.Count}-{version}", scoreToken = Id,
                score = subject == 4 ? new { earned = 101, maximum = 118, a = 88, b = 13 }
                    : new { earned = 58, maximum = 100, a = 36, b = 22 },
                pages = pages.Select((id, i) => new { id, position = i + 1,
                    markCount = documents.TryGetValue(id, out var d) ? d.GetProperty("marks").GetArrayLength() : 0 })
            };
            switch (name)
            {
                case "get_exam_analysis_context":
                    return new { exam, versions = new { provider = 1, report = 1, annotation = 1, skill = "1.0.0", guide = "1.0.0" } };
                case "get_exam": return exam;
                case "get_exam_page":
                case "preview_exam_annotations":
                case "save_exam_annotations":
                case "get_exam_annotations":
                    var position = input.GetProperty("position").GetInt32();
                    var pageId = input.GetProperty("pageId").GetGuid();
                    Assert.Equal(pages[position - 1], pageId);
                    if (name == "save_exam_annotations")
                    {
                        documents.Add(pageId, input.GetProperty("document"));
                        return new { position, pageId, editToken = request };
                    }
                    if (name == "get_exam_annotations") return new { document = documents[pageId] };
                    return new { pageId, position };
                case "submit_exam_mistakes":
                    Assert.Equal(exam.fingerprint, input.GetProperty("fingerprint").GetString());
                    foreach (var q in input.GetProperty("questions").EnumerateArray())
                        pending.Add(JsonSerializer.SerializeToElement(new { questionId = q.GetProperty("questionId"),
                            itemId = Guid.NewGuid(), studentAnswer = q.GetProperty("studentAnswer"),
                            referenceAnswer = q.GetProperty("referenceAnswer"), evidence = q.GetProperty("evidence"),
                            pictureSha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(q.GetRawText()))) }));
                    return new { version = ++version, pending = pending.Count };
                case "get_exam_review":
                    if (input.TryGetProperty("itemId", out var item))
                        return pending.Single(q => q.GetProperty("itemId").GetGuid() == item.GetGuid());
                    return new { version, items = pending, pending = pending.Count };
                case "confirm_exam_mistakes":
                    Assert.Equal(version, input.GetProperty("expectedVersion").GetInt32());
                    var completed = new List<Guid>();
                    foreach (var pair in input.GetProperty("pairs").EnumerateArray().Take(input.GetProperty("limit").GetInt32()))
                    {
                        var q = pending.Single(p => p.GetProperty("itemId").GetGuid() == pair.GetProperty("itemId").GetGuid());
                        foreach (var key in new[] { "questionId", "pictureSha256" })
                            Assert.Equal(q.GetProperty(key).GetString(), pair.GetProperty(key).GetString());
                        pending.Remove(q);
                        confirmed.Add(q);
                        completed.Add(q.GetProperty("itemId").GetGuid());
                    }
                    return receipts[request] = new { version = ++version, completed, pending = pending.Count };
                case "list_exam_mistakes": return new { items = confirmed };
                case "save_exam_report":
                    Assert.Null(draft);
                    draft = input.GetProperty("body").GetString();
                    receipts.Add(request, new { revision = 1 });
                    return null; // durable write with a lost response
                case "get_exam_report_draft": return new { body = draft };
                case "validate_exam_analysis": return new { ready = pending.Count == 0 && draft != null, exam.fingerprint };
                case "publish_exam_report":
                    Assert.Equal(exam.fingerprint, input.GetProperty("fingerprint").GetString());
                    published = draft;
                    return new { revision = 1 };
                case "get_exam_report": return new { body = published };
                default: throw new InvalidOperationException();
            }
        }
    }

    [Theory]
    [InlineData("native", 4)]
    [InlineData("fallback", 4)]
    [InlineData("local", 4)]
    [InlineData("native", 5)]
    [InlineData("fallback", 5)]
    [InlineData("local", 5)]
    public async Task RehearseExamAsync(string mode, int subject)
    {
        var paper = new ExamScenario(subject);
        var registrations = new ServiceCollection();
        registrations.AddRuoyuMcp();
        var packages = new List<SkillPackage>();
        foreach (var policy in registrations.Select(s => s.ImplementationInstance).OfType<SkillPackage.Policy>()
            .Where(p => p.Name != "emenda-mistake-summary"))
            packages.Add(await paper.InstallAsync(policy));
        Assert.Equal(5, packages.Count);
        var main = packages.Single(p => p.Release.Name == "emenda-exam-analysis");
        var guide = packages.Single(p => p.Release.Name == "emenda-mistake-analysis")
            .Files.Single(f => f.Uri.EndsWith($"/references/{paper.Guide}.md", StringComparison.Ordinal));
        Assert.Contains("guide 1.0.0", guide.Text);
        using var directory = new TempDirectory();
        var owner = Guid.NewGuid();
        var learner = Guid.NewGuid();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = learner.ToString(), Name = "Test" }] };
        fixture.MockTeacherHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new { isTeacher = true, studentPortalEnabled = false, subjects = new[] { subject } }) });
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var upstream = new EmendaHandler(true) { Student = learner.ToString(), Actor = owner, Paper = paper };
        var exams = new Mock<IEmendaHttpClient>();
        exams.Setup(c => c.CollectionAsync(learner, HttpMethod.Get, $"exams/{paper.Id}", null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new EmendaCollectionResponse(JsonSerializer.SerializeToUtf8Bytes(
                new { data = new { id = paper.Id, subject } }), "application/json"));
        using var factory = fixture.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<SkillPackage.Policy>();
            foreach (var p in packages) s.AddSingleton(p.Release);
            s.AddSingleton(new McpGrants(TimeProvider.System, directory.Path));
            s.AddSingleton(signing.Options);
            s.AddSingleton(exams.Object);
            s.AddSingleton(_ => new EmendaStudentAssertionSigner(signing.Options));
            s.AddHttpClient(McpAccessMiddleware.ClientName).ConfigurePrimaryHttpMessageHandler(() => upstream);
        }));
        var config = factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["MistakeService:ApiKey"] = "fixture-key";
        config["Mcp:ProviderDiscovery"] = config["Mcp:ExamOperations"] = config["Mcp:Skills"] = "true";
        using var human = factory.CreateClient();
        Login(human, owner.ToString());
        async Task<Guid> Authorize(HttpClient http, string[] tools)
        {
            var pair = await (await http.PostAsync("/api/mcp/device", null)).Content.ReadFromJsonAsync<JsonElement>();
            var approved = await human.PostAsJsonAsync("/api/mcp/approve", new { code = pair.GetProperty("code"), studentId = learner, tools });
            approved.EnsureSuccessStatusCode();
            var token = await http.PostAsJsonAsync("/api/mcp/token", pair);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
            return (await approved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        static HttpClientTransport Transport(HttpClient http) => new(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp
        }, http);
        using var preview = factory.CreateClient();
        var limited = await Authorize(preview, main.Release.Required);
        await using var reader = await McpClient.CreateAsync(Transport(preview));
        using var agent = factory.CreateClient();
        var grant = await Authorize(agent, ExamOperations.Names.Where(n => !n.Contains("export")).ToArray());
        await using var client = await McpClient.CreateAsync(Transport(agent));
        static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        var catalog = mode == "native"
            ? (await SkillFixture.NativeAsync(agent, "skills/list", null, default)).GetProperty("result")
            : JsonSerializer.Deserialize<JsonElement>(Text(await client.CallToolAsync("list_skills")));
        foreach (var pkg in packages)
        {
            var skill = catalog.GetProperty("skills").EnumerateArray().Single(s => s.GetProperty("uri").ValueEquals(pkg.Entry));
            Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(pkg.Metadata), skill));
            foreach (var file in pkg.Files)
            {
                var text = mode switch
                {
                    "native" => (await SkillFixture.NativeAsync(agent, "resources/read", file.Uri, default))
                        .GetProperty("result").GetProperty("contents")[0].GetProperty("text").GetString(),
                    "fallback" => Text(await client.CallToolAsync(file.Uri == pkg.Entry ? "get_skill" : "get_skill_reference",
                        new Dictionary<string, object?> { ["uri"] = file.Uri, ["sha256"] = pkg.Release.Digest })),
                    _ => file.Text
                };
                Assert.Equal(file.Text, text);
            }
        }
        CallToolRequestParams Request(string op, object input, Guid? id = null) => new()
        {
            Name = "emenda_" + op,
            Meta = new JsonObject { ["ruoyu.study/release"] = new JsonObject {
                ["version"] = main.Release.Version, ["sha256"] = main.Release.Digest } },
            Arguments = new Dictionary<string, JsonElement>
            {
                ["examId"] = JsonSerializer.SerializeToElement(paper.Id),
                ["requestId"] = JsonSerializer.SerializeToElement(id ?? Guid.NewGuid()),
                ["payload"] = JsonSerializer.SerializeToElement(JsonSerializer.Serialize(input))
            }
        };
        foreach (var op in new[] { "publish_exam_report", "confirm_exam_mistakes" })
            Assert.True((await reader.CallToolAsync(Request(op, new { }))).IsError);
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{limited}")).StatusCode);
        async Task<JsonElement> Call(string op, object input, Guid? id = null, bool lost = false)
        {
            var call = Request(op, input, id);
            var result = mode == "native"
                ? (await SkillFixture.NativeAsync(agent, "tools/call", null, default, call: call))
                    .GetProperty("result").Deserialize<CallToolResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!
                : await client.CallToolAsync(call);
            Assert.Equal(lost, result.IsError == true);
            return lost ? default : JsonSerializer.Deserialize<JsonElement>(Text(result)).GetProperty("data");
        }

        var context = await Call("get_exam_analysis_context", new { });
        var versions = context.GetProperty("versions");
        foreach (var key in new[] { "provider", "report", "annotation" }) Assert.Equal(1, versions.GetProperty(key).GetInt32());
        foreach (var key in new[] { "skill", "guide" }) Assert.Equal("1.0.0", versions.GetProperty(key).GetString());
        var inventory = context.GetProperty("exam").GetProperty("pages").EnumerateArray().ToArray();
        Assert.Equal(paper.Pages, inventory.Length);
        foreach (var page in inventory)
        {
            var pageId = page.GetProperty("id");
            var position = page.GetProperty("position").GetInt32();
            var read = new { position, pageId };
            var original = await Call("get_exam_page", read);
            Assert.Equal(pageId.GetGuid(), original.GetProperty("pageId").GetGuid());
            int count = paper.Marks / paper.Pages + (position <= paper.Marks % paper.Pages ? 1 : 0);
            var batchId = Guid.NewGuid();
            var marks = Enumerable.Range(1, count).Select(i => new { id = Guid.NewGuid(), batchId,
                type = "check", x = 0.1, y = i * 0.05, size = 0.02, width = 0.002, color = "#ff0000" }).ToArray();
            var edit = new { position, pageId, baseEditToken = (string?)null, document = new { version = 1, marks } };
            await Call("preview_exam_annotations", edit);
            var stored = await Call("save_exam_annotations", edit);
            await Call("preview_exam_annotations", new { position, pageId, baseEditToken = stored.GetProperty("editToken"), document = (string?)null });
            var saved = await Call("get_exam_annotations", read);
            Assert.True(JsonElement.DeepEquals(saved.GetProperty("document"), JsonSerializer.SerializeToElement(edit.document)));
        }

        var wrong = subject == 4 ? "0.2 A" : "Ca²⁺ + CO₃²⁻ → Ca²⁺ + CO₃²⁻";
        var correction = subject == 4 ? "开关闭合后短接了 10 Ω。沿导线描一遍，再用 0.3 × 20 = 6 V 验算。"
            : "碳酸钙沉淀不能拆。先标物态，消去旁观离子后核对原子数和总电荷。";
        var questions = Enumerable.Range(0, paper.Count).Select(i => new
        {
            questionId = Guid.NewGuid(), statement = $"Q{i + 1}", studentAnswer = wrong, referenceAnswer = paper.Answer,
            evidence = $"P{i + 1} final box", explanation = correction, outcome = "incorrect",
            regions = new[] { new { sourceId = inventory[i].GetProperty("id"), x0 = 0.1, y0 = 0.1, x1 = 0.9, y1 = 0.8 } }
        }).ToArray();
        var marked = await Call("get_exam", new { });
        await Call("submit_exam_mistakes", new { questions, expectedVersion = 0, fingerprint = marked.GetProperty("fingerprint") });
        var reviewed = new HashSet<Guid>();
        for (int chunk = 0; chunk < 2; ++chunk)
        {
            var queue = await Call("get_exam_review", new { page = 1 });
            var expectedVersion = queue.GetProperty("version");
            var pairs = new List<object>();
            foreach (var item in queue.GetProperty("items").EnumerateArray())
            {
                var itemId = item.GetProperty("itemId").GetGuid();
                var questionId = item.GetProperty("questionId").GetGuid();
                var q = questions.Single(q => q.questionId == questionId);
                var detail = await Call("get_exam_review", new { itemId, questionId, expectedVersion });
                Assert.Equal(q.studentAnswer, detail.GetProperty("studentAnswer").GetString());
                Assert.Equal(q.evidence, detail.GetProperty("evidence").GetString());
                Assert.DoesNotContain(itemId, reviewed);
                pairs.Add(new { itemId, questionId, pictureSha256 = detail.GetProperty("pictureSha256") });
            }
            var decision = new { expectedVersion, pairs, scope = "selected", decisionType = "confirm", limit = 5 };
            var request = Guid.NewGuid();
            var receipt = await Call("confirm_exam_mistakes", decision, request);
            Assert.True(JsonElement.DeepEquals(receipt, await Call("confirm_exam_mistakes", decision, request)));
            foreach (var id in receipt.GetProperty("completed").EnumerateArray()) Assert.True(reviewed.Add(id.GetGuid()));
        }
        var confirmed = (await Call("list_exam_mistakes", new { })).GetProperty("items");
        Assert.Equal(paper.Count, confirmed.GetArrayLength());
        Assert.Equal(paper.Count, reviewed.Count);
        foreach (var item in confirmed.EnumerateArray())
        {
            Assert.True(reviewed.Remove(item.GetProperty("itemId").GetGuid()));
            Assert.Equal(paper.Answer, item.GetProperty("referenceAnswer").GetString());
            Assert.Equal(wrong, item.GetProperty("studentAnswer").GetString());
        }
        var body = $"# {mode}\n\n{paper.Score}\n\n" + string.Join("\n\n",
            questions.Select(q => $"{q.statement} {q.evidence} {q.studentAnswer} → {q.referenceAnswer} {correction}"));
        var save = new { expectedRevision = 0, formatVersion = 1, body, reason = "synthetic" };
        var writeId = Guid.NewGuid();
        await Call("save_exam_report", save, writeId, lost: true);
        var revision = (await Call("save_exam_report", save, writeId)).GetProperty("revision");
        Assert.Equal(body, (await Call("get_exam_report_draft", new { })).GetProperty("body").GetString());
        var check = await Call("validate_exam_analysis", new { expectedRevision = revision });
        Assert.True(check.GetProperty("ready").GetBoolean());
        await Call("publish_exam_report", new { expectedRevision = revision, expectedPublished = (int?)null,
            fingerprint = check.GetProperty("fingerprint") });
        Assert.Equal(body, (await Call("get_exam_report", new { revision })).GetProperty("body").GetString());
        var final = await Call("get_exam", new { });
        var score = final.GetProperty("score");
        Assert.Equal(score.GetProperty("earned").GetInt32(), score.GetProperty("a").GetInt32() + score.GetProperty("b").GetInt32());
        Assert.Equal(paper.Score, $"{score.GetProperty("earned")}/{score.GetProperty("maximum")}");
        Assert.Equal(paper.Marks, final.GetProperty("pages").EnumerateArray().Sum(p => p.GetProperty("markCount").GetInt32()));
        Assert.Equal(HttpStatusCode.NoContent, (await human.DeleteAsync($"/api/mcp/grants/{grant}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }
}
