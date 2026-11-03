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
/// status "rejected" with the trimmed reason while existing fields stay unchanged.
/// </summary>
public sealed class VocabularyNotebookHttpEndpointTests
{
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
            new[] { "id", "wordKey", "meaningKey", "word", "partOfSpeech", "meaning", "status", "reviewComment", "addedBy", "addedByTeacherId", "addedAt", "learned" },
            items["qwzx"].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(("rejected", "不是英文单词", "teacher", teacher.ToString()),
            (items["qwzx"].GetProperty("status").GetString(), items["qwzx"].GetProperty("reviewComment").GetString(),
                items["qwzx"].GetProperty("addedBy").GetString(), items["qwzx"].GetProperty("addedByTeacherId").GetString()));
        Assert.Equal(("rejected", JsonValueKind.Null), (items["zxqw"].GetProperty("status").GetString(), items["zxqw"].GetProperty("reviewComment").ValueKind));
        Assert.Equal(("pending", JsonValueKind.Null), (items["serendipity"].GetProperty("status").GetString(), items["serendipity"].GetProperty("reviewComment").ValueKind));
        Assert.Equal("2026-11-01T01:00:00+00:00", items["qwzx"].GetProperty("addedAt").GetString());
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

    private sealed class Lexarbor(string body) : HttpMessageHandler, IHttpClientFactory
    {
        public string? LastPath { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastPath = request.RequestUri!.AbsolutePath.TrimStart('/');
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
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

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.DisposeAsync();
            Directory.Delete(keyDirectory, recursive: true);
        }
    }
}
