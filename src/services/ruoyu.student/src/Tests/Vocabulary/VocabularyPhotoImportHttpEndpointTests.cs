using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// The photo preview route on a loopback Kestrel host with fake ports: one multipart <c>file</c> part in, candidates
/// out with their state, preselected meaning and options; a missing or non-image file is 400 before recognition, and
/// an unavailable port is 503 with the stable code.
/// </summary>
public sealed class VocabularyPhotoImportHttpEndpointTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    [Fact]
    public async Task ThePreviewAnswersCandidates()
    {
        var student = Guid.NewGuid();
        var ports = new Ports();
        await using var host = await Host.StartAsync(ports, student);

        using var response = await host.Client.PostAsync($"/api/vocabulary/students/{student}/notebook/photo", Photo(Jpeg, "image/jpeg"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var candidates = body.RootElement.GetProperty("data").GetProperty("candidates").EnumerateArray().ToList();
        Assert.Equal(3, candidates.Count);
        Assert.Equal(
            new[] { "word", "recognized", "partOfSpeech", "meaning", "state", "meaningId", "meanings" },
            candidates[0].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(("apple", "matched", "m-apple"), (candidates[0].GetProperty("word").GetString(),
            candidates[0].GetProperty("state").GetString(), candidates[0].GetProperty("meaningId").GetString()));
        var option = candidates[0].GetProperty("meanings")[0];
        Assert.Equal(("m-apple", "苹果", "Book"), (option.GetProperty("meaningId").GetString(), option.GetProperty("meaning").GetString(),
            option.GetProperty("bookName").GetString()));
        Assert.Equal(("belief", "信念；信仰（确信）", "new", JsonValueKind.Null), (candidates[1].GetProperty("word").GetString(),
            candidates[1].GetProperty("meaning").GetString(), candidates[1].GetProperty("state").GetString(), candidates[1].GetProperty("meaningId").ValueKind));
        Assert.Equal(("quokka", "new", ""), (candidates[2].GetProperty("word").GetString(),
            candidates[2].GetProperty("state").GetString(), candidates[2].GetProperty("meaning").GetString()));
        Assert.Equal(1, ports.Recognitions);
    }

    [Fact]
    public async Task BadInputIs400_AndUnavailablePortsAre503()
    {
        var student = Guid.NewGuid();
        var ports = new Ports();
        await using var host = await Host.StartAsync(ports, student);
        var route = $"/api/vocabulary/students/{student}/notebook/photo";

        using var text = await host.Client.PostAsync(route, Photo("hello"u8.ToArray(), "image/jpeg"));
        using var json = await host.Client.PostAsync(route, new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        using var wrongName = new MultipartFormDataContent { { new ByteArrayContent(Jpeg), "image", "a.jpg" } };
        using var misnamed = await host.Client.PostAsync(route, wrongName);
        foreach (var response in new[] { text, json, misnamed })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("VOCAB_PHOTO_INVALID", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
        }

        Assert.Equal(0, ports.Recognitions);
        using var unknown = await host.Client.PostAsync($"/api/vocabulary/students/{Guid.NewGuid()}/notebook/photo", Photo(Jpeg, "image/jpeg"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        ports.Unavailable = true;
        using var unavailable = await host.Client.PostAsync(route, Photo(Jpeg, "image/jpeg"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("VOCAB_PHOTO_IMPORT_UNAVAILABLE", JsonDocument.Parse(await unavailable.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());

        ports.Unavailable = false;
        ports.CatalogUnavailable = true;
        using var catalogUnavailable = await host.Client.PostAsync(route, Photo(Jpeg, "image/jpeg"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, catalogUnavailable.StatusCode);
        Assert.Equal("VOCAB_CATALOG_UNAVAILABLE", JsonDocument.Parse(await catalogUnavailable.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
    }

    private static MultipartFormDataContent Photo(byte[] bytes, string type)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { file, "file", "photo.jpg" } };
    }

    private sealed class Ports : IVocabularyPhotoRecognizer, IVocabularyPhotoCatalog, IVocabularyNotebookCatalog
    {
        public int Recognitions { get; private set; }

        public bool Unavailable { get; set; }
        public bool CatalogUnavailable { get; set; }

        public Task<IReadOnlyList<VocabRecognizedBlock>> RecognizeAsync(VocabPhoto photo, CancellationToken cancellationToken = default)
        {
            Recognitions++;
            if (Unavailable) throw new VocabPhotoImportUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabRecognizedBlock>>(
                [new VocabRecognizedBlock("text", "apple n. 苹果\nbelief n. 信念；信仰（确信）\nquokka", "plain", [])]);
        }

        public Task<IReadOnlyDictionary<string, IReadOnlyList<VocabCatalogMeaning>>> LookupMeaningsAsync(
            IReadOnlyList<string> words, CancellationToken cancellationToken)
        {
            if (CatalogUnavailable) throw new VocabCatalogUnavailableException();
            return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<VocabCatalogMeaning>>>(
                words.ToDictionary(word => word, word => word == "apple"
                    ? (IReadOnlyList<VocabCatalogMeaning>)[new("w-apple", "apple", "apple", null, null, "book-1", "Book", "m-apple", "n.", "苹果", "苹果")]
                    : []));
        }

        public Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Photo import uses batch lookup.");

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException();

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException();
    }

    private sealed class Host(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client => client;

        public static async Task<Host> StartAsync(Ports ports, Guid student)
        {
            var database = Guid.NewGuid().ToString();
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));
            builder.Services.AddDbContext<StudentDbContext>(db => db.UseInMemoryDatabase(database));
            builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
            builder.Services.AddSingleton<IVocabularyPhotoRecognizer>(ports);
            builder.Services.AddSingleton<IVocabularyPhotoCatalog>(ports);
            builder.Services.AddSingleton<IVocabularyNotebookCatalog>(ports);
            builder.Services.AddScoped<VocabularyPhotoImportService>();
            // The other notebook routes on the same group need their service to bind.
            builder.Services.AddScoped<IVocabNotebookRepository, VocabNotebookRepository>();
            builder.Services.AddScoped<IMemoryCardRepository, MemoryCardRepository>();
            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
            builder.Services.AddScoped<VocabularyNotebookService>();
            var app = builder.Build();
            using (var scope = app.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
                context.StudentProfiles.Add(new StudentProfileEntity { Id = student, Name = "s" });
                await context.SaveChangesAsync();
            }

            app.MapVocabularyNotebookHttpEndpoints();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Host(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) });
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }
}
