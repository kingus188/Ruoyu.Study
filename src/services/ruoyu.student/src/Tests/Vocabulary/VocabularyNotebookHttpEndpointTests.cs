using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Notebook GET contract on a loopback Kestrel host: the real Lexarbor integration client reads the optional
/// reviewComment of a rejected submission (absent in older Lexarbor versions), and the item answers
/// status "rejected" with the trimmed reason while existing fields stay unchanged. The resubmit route validates the
/// actor and text, answers 404/409 without calling Lexarbor, forwards the edited text and returns the updated item.
/// An approval with changed text answers the item with original {word, partOfSpeech, meaning} and the note; other items
/// answer original null.
/// </summary>
public sealed class VocabularyNotebookHttpEndpointTests
{
    [Fact]
    public async Task MultipleSourcesAreProjectedWithAConfirmedLegacySourceAndNoCatalogIdentifiers()
    {
        var student = Guid.NewGuid();
        await using var host = await Host.StartAsync(new Lexarbor("{\"success\":true,\"data\":{\"items\":[]}}"), context =>
        {
            context.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "s" });
            var item = new VocabNotebookItemEntity
            {
                Id = Guid.NewGuid(), StudentId = student, WordKey = "eased", Word = "eased", MeaningKey = "缓解", Meaning = "缓解",
                Status = 1, BookId = "book", WordId = "target-id", MeaningId = "target-meaning", AddedBy = 1,
                AddedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            };
            foreach (var type in new[] { "past_participle", "past_tense" })
                item.FamilySources.Add(new()
                {
                    Id = Guid.NewGuid(), NotebookItemId = item.Id, SourceWordKey = "ease", SourceWord = "ease", SourceWordId = "source-id",
                    RelationType = type, Direction = "outgoing", RelationId = type,
                    SourceBookId = type == "past_tense" ? "source-book" : string.Empty,
                    SourceMeaningId = type == "past_tense" ? "source-meaning" : string.Empty,
                    TargetWordId = "target-id", TargetBookId = "book", TargetMeaningId = "target-meaning",
                });
            context.VocabNotebookItems.Add(item);
        });
        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/notebook");
        response.EnsureSuccessStatusCode();
        var item = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement
            .GetProperty("data").GetProperty("items")[0];
        Assert.Equal(2, item.GetProperty("familySources").GetArrayLength());
        Assert.Equal("past_tense", item.GetProperty("familySource").GetProperty("relationType").GetString());
        foreach (var source in item.GetProperty("familySources").EnumerateArray())
            Assert.Equal(["word", "relationType", "direction"], source.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task RejectedSubmissionsAreListedWithTheirReason()
    {
        var student = Guid.NewGuid();
        var teacher = Guid.NewGuid();
        var lexarbor = new Lexarbor("""
            {"success":true,"data":{"items":[
              {"id":"sub-1","status":"rejected","word":"qwzx","partOfSpeech":"n.","meaning":"乱码","wordKey":"qwzx","meaningKey":"乱码","definitionKept":false,"reviewComment":"  不是英文单词  "},
              {"id":"sub-2","status":"rejected","word":"zxqw","partOfSpeech":null,"meaning":"乱码","wordKey":"zxqw","meaningKey":"乱码","definitionKept":false},
              {"id":"sub-3","status":"pending","word":"serendipity","partOfSpeech":"n.","meaning":"意外发现","wordKey":"serendipity","meaningKey":"意外发现","definitionKept":false,"reviewComment":null}]}}
            """);
        await using var host = await Host.StartAsync(lexarbor, context =>
        {
            context.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "s" });
            context.VocabNotebookItems.AddRange(
                Pending(student, "qwzx", "sub-1", teacher, new DateTimeOffset(2026, 11, 1, 1, 0, 0, TimeSpan.Zero)),
                Pending(student, "zxqw", "sub-2", null, new DateTimeOffset(2026, 11, 1, 2, 0, 0, TimeSpan.Zero)),
                Pending(student, "serendipity", "sub-3", null, new DateTimeOffset(2026, 11, 1, 3, 0, 0, TimeSpan.Zero)));
        });

        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/notebook");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("integration/meaning-submissions/lookup", lexarbor.LastPath);
        var items = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("items")
            .EnumerateArray().ToDictionary(item => item.GetProperty("word").GetString()!);
        Assert.Equal(
            new[] { "id", "wordKey", "meaningKey", "word", "partOfSpeech", "meaning", "status", "reviewComment", "original", "familySources", "familySource", "addedBy", "addedByTeacherId", "addedAt", "learned" },
            items["qwzx"].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(("rejected", "不是英文单词", "teacher", teacher.ToString()),
            (items["qwzx"].GetProperty("status").GetString(), items["qwzx"].GetProperty("reviewComment").GetString(),
                items["qwzx"].GetProperty("addedBy").GetString(), items["qwzx"].GetProperty("addedByTeacherId").GetString()));
        Assert.Equal(("rejected", JsonValueKind.Null), (items["zxqw"].GetProperty("status").GetString(), items["zxqw"].GetProperty("reviewComment").ValueKind));
        Assert.Equal(("pending", JsonValueKind.Null), (items["serendipity"].GetProperty("status").GetString(), items["serendipity"].GetProperty("reviewComment").ValueKind));
        Assert.Equal("2026-11-01T01:00:00+00:00", items["qwzx"].GetProperty("addedAt").GetString());
        Assert.All(items.Values, item => Assert.Equal(JsonValueKind.Null, item.GetProperty("original").ValueKind));
    }

    [Fact]
    public async Task RevisedApprovalsAreListedWithTheEnteredTextAndTheNote()
    {
        var student = Guid.NewGuid();
        var lexarbor = new Lexarbor("""
            {"success":true,"data":{"items":[
              {"id":"sub-1","status":"approved","word":"zeal","partOfSpeech":"n.","meaning":"热情心","wordKey":"zeal","meaningKey":"热情心","definitionKept":false,
               "resultBookId":"book-s","resultWordId":"w-zeal","resultMeaningId":"m-zeal","resultWord":"zeal","resultPartOfSpeech":"n.","resultMeaning":"热情",
               "resultWordKey":"zeal","resultMeaningKey":"热情","reviewComment":" 改为常用释义 "},
              {"id":"sub-2","status":"approved","word":"calm","partOfSpeech":null,"meaning":"平静的","wordKey":"calm","meaningKey":"平静的","definitionKept":false,
               "resultBookId":"book-s","resultWordId":"w-calm","resultMeaningId":"m-calm","resultWord":"calm","resultPartOfSpeech":"adj.","resultMeaning":"平静的",
               "resultWordKey":"calm","resultMeaningKey":"平静的"},
              {"id":"sub-3","status":"approved","word":"serendipity","partOfSpeech":"n.","meaning":"m-serendipity","wordKey":"serendipity","meaningKey":"m-serendipity","definitionKept":true,
               "resultBookId":"book-s","resultWordId":"w-s","resultMeaningId":"m-s","resultWord":"serendipity","resultPartOfSpeech":"n.","resultMeaning":"m-serendipity",
               "resultWordKey":"serendipity","resultMeaningKey":"m-serendipity","reviewComment":null}]}}
            """);
        var zeal = Pending(student, "zeal", "sub-1", null, new DateTimeOffset(2026, 11, 1, 1, 0, 0, TimeSpan.Zero));
        zeal.PartOfSpeech = "n.";
        zeal.MeaningKey = zeal.Meaning = "热情心";
        var calm = Pending(student, "calm", "sub-2", null, new DateTimeOffset(2026, 11, 1, 2, 0, 0, TimeSpan.Zero));
        calm.MeaningKey = calm.Meaning = "平静的";
        await using var host = await Host.StartAsync(lexarbor, context =>
        {
            context.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "s" });
            context.VocabNotebookItems.AddRange(calm, zeal,
                Pending(student, "serendipity", "sub-3", null, new DateTimeOffset(2026, 11, 1, 3, 0, 0, TimeSpan.Zero)));
        });

        using var response = await host.Client.GetAsync($"/api/vocabulary/students/{student}/notebook");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("items")
            .EnumerateArray().ToDictionary(item => item.GetProperty("word").GetString()!);
        Assert.All(items.Values, item => Assert.Equal("ready", item.GetProperty("status").GetString()));
        Assert.Equal(("热情", "改为常用释义"), (items["zeal"].GetProperty("meaning").GetString(), items["zeal"].GetProperty("reviewComment").GetString()));
        var original = items["zeal"].GetProperty("original");
        Assert.Equal(new[] { "word", "partOfSpeech", "meaning" }, original.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(("zeal", "n.", "热情心"), (original.GetProperty("word").GetString(), original.GetProperty("partOfSpeech").GetString(),
            original.GetProperty("meaning").GetString()));
        Assert.Equal((JsonValueKind.Null, "adj."), (items["calm"].GetProperty("reviewComment").ValueKind, items["calm"].GetProperty("partOfSpeech").GetString()));
        Assert.Equal(("calm", JsonValueKind.Null, "平静的"), (items["calm"].GetProperty("original").GetProperty("word").GetString(),
            items["calm"].GetProperty("original").GetProperty("partOfSpeech").ValueKind, items["calm"].GetProperty("original").GetProperty("meaning").GetString()));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null),
            (items["serendipity"].GetProperty("original").ValueKind, items["serendipity"].GetProperty("reviewComment").ValueKind));
    }

    [Fact]
    public async Task ARejectedItemIsResubmittedThroughTheRoute()
    {
        var student = Guid.NewGuid();
        var other = Guid.NewGuid();
        var teacher = Guid.NewGuid();
        var rejected = Pending(student, "qwzx", "sub-1", teacher, new DateTimeOffset(2026, 11, 1, 1, 0, 0, TimeSpan.Zero));
        rejected.Status = (short)VocabNotebookItemStatus.Rejected;
        rejected.ReviewComment = "不是英文单词";
        var pending = Pending(student, "serendipity", "sub-3", null, new DateTimeOffset(2026, 11, 1, 3, 0, 0, TimeSpan.Zero));
        var lexarbor = new Lexarbor("""
            {"success":true,"data":{"id":"sub-2","status":"pending","word":"qwzx","partOfSpeech":"n.","meaning":"m-qwzx","wordKey":"qwzx","meaningKey":"m-qwzx","definitionKept":false}}
            """);
        await using var host = await Host.StartAsync(lexarbor, context =>
        {
            context.StudentProfiles.AddRange(new StudentProfileEntity { Id = student, Name = "s" }, new StudentProfileEntity { Id = other, Name = "o" });
            context.VocabNotebookItems.AddRange(rejected, pending);
        });

        Task<HttpResponseMessage> ResubmitAsync(Guid owner, Guid item, string body) => host.Client.PostAsync(
            $"/api/vocabulary/students/{owner}/notebook/items/{item}/resubmit", new StringContent(body, Encoding.UTF8, "application/json"));
        const string Body = """{"actor":{"type":"student"},"word":" qwzx ","partOfSpeech":"n.","meaning":"m-qwzx"}""";

        await AssertErrorAsync(await ResubmitAsync(student, rejected.Id, """{"word":"qwzx","meaning":"m"}"""), 400, "VOCAB_NOTEBOOK_ACTOR_INVALID");
        await AssertErrorAsync(await ResubmitAsync(student, rejected.Id, """{"actor":{"type":"student"},"word":" ","meaning":"m"}"""), 400, "VOCAB_NOTEBOOK_INVALID");
        await AssertErrorAsync(await ResubmitAsync(other, rejected.Id, Body), 404, "VOCAB_NOTEBOOK_ITEM_NOT_FOUND");
        await AssertErrorAsync(await ResubmitAsync(student, pending.Id, Body), 409, "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED");
        Assert.Null(lexarbor.LastPath);

        using var response = await ResubmitAsync(student, rejected.Id, Body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("integration/meaning-submissions", lexarbor.LastPath);
        using (var sent = JsonDocument.Parse(lexarbor.LastBody!))
            Assert.Equal(("qwzx", "n.", "m-qwzx"), (sent.RootElement.GetProperty("word").GetString(),
                sent.RootElement.GetProperty("partOfSpeech").GetString(), sent.RootElement.GetProperty("meaning").GetString()));
        var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(
            new[] { "id", "wordKey", "meaningKey", "word", "partOfSpeech", "meaning", "status", "reviewComment", "original", "familySources", "familySource", "addedBy", "addedByTeacherId", "addedAt", "learned" },
            data.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal((rejected.Id.ToString(), "pending", JsonValueKind.Null, "teacher", "2026-11-01T01:00:00+00:00"),
            (data.GetProperty("id").GetString(), data.GetProperty("status").GetString(), data.GetProperty("reviewComment").ValueKind,
                data.GetProperty("addedBy").GetString(), data.GetProperty("addedAt").GetString()));
        await AssertErrorAsync(await ResubmitAsync(student, rejected.Id, Body), 409, "VOCAB_NOTEBOOK_ITEM_NOT_REJECTED");
    }

    [Fact]
    public async Task ResubmittingWhileLexarborIsUnavailableChangesNothing()
    {
        var student = Guid.NewGuid();
        var rejected = Pending(student, "qwzx", "sub-1", null, new DateTimeOffset(2026, 11, 1, 1, 0, 0, TimeSpan.Zero));
        rejected.Status = (short)VocabNotebookItemStatus.Rejected;
        rejected.ReviewComment = "不是英文单词";
        var lexarbor = new Lexarbor("""{"success":false}""", HttpStatusCode.ServiceUnavailable);
        await using var host = await Host.StartAsync(lexarbor, context =>
        {
            context.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "s" });
            context.VocabNotebookItems.Add(rejected);
        });

        using var response = await host.Client.PostAsync($"/api/vocabulary/students/{student}/notebook/items/{rejected.Id}/resubmit",
            new StringContent("""{"actor":{"type":"teacher","teacherId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff"},"word":"qwzx","meaning":"乱码"}""", Encoding.UTF8, "application/json"));

        await AssertErrorAsync(response, 503, "VOCAB_CATALOG_UNAVAILABLE");
        Assert.Equal("integration/meaning-submissions", lexarbor.LastPath);
        var stored = await host.ReadAsync(context => context.VocabNotebookItems.AsNoTracking().SingleAsync());
        Assert.Equal(((short)VocabNotebookItemStatus.Rejected, "sub-1", "不是英文单词", rejected.UpdatedAt),
            (stored.Status, stored.SubmissionId, stored.ReviewComment, stored.UpdatedAt));
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, int status, string code)
    {
        using (response)
        {
            Assert.Equal(status, (int)response.StatusCode);
            Assert.Equal(code, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
        }
    }

    private static VocabNotebookItemEntity Pending(Guid student, string word, string submission, Guid? teacher, DateTimeOffset addedAt) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = student,
        WordKey = word,
        MeaningKey = "m-" + word,
        Word = word,
        Meaning = "m-" + word,
        Status = (short)VocabNotebookItemStatus.Pending,
        SubmissionId = submission,
        AddedBy = (short)(teacher is null ? VocabNotebookActorType.Student : VocabNotebookActorType.Teacher),
        AddedByTeacherId = teacher,
        AddedAt = addedAt,
        UpdatedAt = addedAt,
    };

    private sealed class Lexarbor(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler, IHttpClientFactory
    {
        public string? LastPath { get; private set; }

        public string? LastBody { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastPath = request.RequestUri!.AbsolutePath.TrimStart('/');
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Host(WebApplication app, HttpClient client, string keyDirectory) : IAsyncDisposable
    {
        public HttpClient Client => client;

        public static async Task<Host> StartAsync(Lexarbor lexarbor, Action<StudentDbContext> seed)
        {
            var keyDirectory = Directory.CreateTempSubdirectory("notebook-endpoint-").FullName;
            var keyPath = Path.Combine(keyDirectory, "integration.pem");
            using (var rsa = RSA.Create(2048)) File.WriteAllText(keyPath, rsa.ExportRSAPrivateKeyPem());
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(keyPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            var options = LexarborIntegrationOptions.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Lexarbor:BaseUrl"] = "https://lexarbor.test",
                ["Lexarbor:Integration:Enabled"] = "true",
                ["Lexarbor:Integration:KeyId"] = "test-key",
                ["Lexarbor:Integration:PrivateKeyPath"] = keyPath,
            }).Build());

            var database = Guid.NewGuid().ToString();
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
            builder.Services.AddDbContext<StudentDbContext>(db => db.UseInMemoryDatabase(database));
            builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
            builder.Services.AddScoped<IVocabNotebookRepository, VocabNotebookRepository>();
            builder.Services.AddScoped<IMemoryCardRepository, MemoryCardRepository>();
            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
            builder.Services.AddSingleton(options);
            builder.Services.AddSingleton<IHttpClientFactory>(lexarbor);
            builder.Services.AddScoped<IVocabularyNotebookCatalog, LexarborIntegrationClient>();
            builder.Services.AddScoped<VocabularyNotebookService>();
            var app = builder.Build();
            using (var scope = app.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
                seed(context);
                await context.SaveChangesAsync();
            }

            app.MapVocabularyNotebookHttpEndpoints();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Host(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) }, keyDirectory);
        }

        public async Task<T> ReadAsync<T>(Func<StudentDbContext, Task<T>> read)
        {
            using var scope = app.Services.CreateScope();
            return await read(scope.ServiceProvider.GetRequiredService<StudentDbContext>());
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.DisposeAsync();
            Directory.Delete(keyDirectory, recursive: true);
        }
    }
}
