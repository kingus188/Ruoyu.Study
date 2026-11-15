using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Photo import adapters (ADR-0027): the settings snapshot, the StructaDoc image recognition client (StructaDoc
/// ADR-0015 contract, v0.1.14-rc.1) and the Lexarbor exact-lookup client.
/// </summary>
public sealed class VocabularyPhotoImportAdapterTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

    private const string RecognizeBody = """
        {"requestId":"r-1","width":800,"height":600,"coordinateFrame":"top-left-origin-normalized","orientation":1,
         "engine":"mineru-cloud","model":"vlm","version":"2.5","diagnostics":[],
         "blocks":[
          {"sequence":0,"type":"title","content":"Unit 1","contentFormat":"plain","bbox":{"x0":0.1,"y0":0.05,"x1":0.4,"y1":0.08},
           "lines":[{"text":"Unit 1","bbox":{"x0":0.1,"y0":0.05,"x1":0.4,"y1":0.08}}]},
          {"sequence":1,"type":"table","content":"<table><tr><td>apple</td><td>苹果</td></tr></table>","contentFormat":"html",
           "bbox":{"x0":0.1,"y0":0.1,"x1":0.9,"y1":0.5},"lines":[],"caption":null},
          {"sequence":2,"type":"image","content":null,"contentFormat":null,"bbox":{"x0":0.1,"y0":0.6,"x1":0.3,"y1":0.8},"lines":[]}]}
        """;

    [Fact]
    public void Options_AreOffByDefault_AndEnabledRequiresEveryKey()
    {
        Assert.False(VocabularyPhotoImportOptions.Read(Config([])).Enabled);
        Assert.False(VocabularyPhotoImportOptions.Read(Config(new() { ["VocabularyPhotoImport:Enabled"] = "false" })).Enabled);
        Assert.Contains("Enabled", Assert.Throws<InvalidOperationException>(() =>
            VocabularyPhotoImportOptions.Read(Config(new() { ["VocabularyPhotoImport:Enabled"] = "yes" }))).Message);

        var enabled = new Dictionary<string, string?>
        {
            ["VocabularyPhotoImport:Enabled"] = "true",
            ["VocabularyPhotoImport:BaseUrl"] = "https://structadoc.test/",
            ["VocabularyPhotoImport:ApiKey"] = "secret",
        };
        Assert.Contains("BaseUrl", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:BaseUrl"] = "https://user:pw@structadoc.test" }))).Message);
        Assert.Contains("ApiKey", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:ApiKey"] = " " }))).Message);
        Assert.Contains("RecognitionBudgetSeconds", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:RecognitionBudgetSeconds"] = "0" }))).Message);
        Assert.Contains("ApiKey", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:ApiKey"] = null }))).Message);

        var options = VocabularyPhotoImportOptions.Read(Config(enabled));
        Assert.Equal((true, "https://structadoc.test", "secret", 150), (options.Enabled, options.BaseUrl, options.ApiKey, options.RecognitionBudgetSeconds));
    }

    [Fact]
    public async Task Recognizer_SendsOneFilePartWithTheScopedKey_AndReadsBlocks()
    {
        var structadoc = new Server(HttpStatusCode.OK, RecognizeBody);
        var recognizer = Recognizer(structadoc);

        var blocks = await recognizer.RecognizeAsync(new VocabPhoto(Png, "image/png"));

        Assert.Equal("https://structadoc.test/api/v1/image/recognize", structadoc.Uri);
        Assert.Equal("ApiKey secret", structadoc.Authorization);
        Assert.Equal("multipart/form-data", structadoc.ContentType);
        Assert.Contains("name=file", structadoc.Body);
        Assert.Contains("Content-Type: image/png", structadoc.Body);
        Assert.Equal(["title", "table", "image"], blocks.Select(block => block.Type));
        Assert.Equal(("Unit 1", 0.05), (blocks[0].Lines[0].Text, blocks[0].Lines[0].Y0));
        Assert.Equal(("html", 0), (blocks[1].ContentFormat, blocks[1].Lines.Count));
        Assert.Null(blocks[2].Content);
    }

    [Theory]
    [InlineData(HttpStatusCode.UnsupportedMediaType, typeof(VocabPhotoInvalidException))]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, typeof(VocabPhotoInvalidException))]
    [InlineData(HttpStatusCode.BadGateway, typeof(VocabPhotoImportUnavailableException))]
    [InlineData(HttpStatusCode.ServiceUnavailable, typeof(VocabPhotoImportUnavailableException))]
    [InlineData(HttpStatusCode.GatewayTimeout, typeof(VocabPhotoImportUnavailableException))]
    [InlineData(HttpStatusCode.Forbidden, typeof(VocabPhotoImportUnavailableException))]
    public async Task Recognizer_MapsFailures(HttpStatusCode status, Type expected)
    {
        var error = await Record.ExceptionAsync(() => Recognizer(new Server(status, """{"code":"x"}""")).RecognizeAsync(new VocabPhoto(Png, "image/png")));
        Assert.IsType(expected, error);
    }

    [Fact]
    public async Task Recognizer_RejectsMalformedAnswers_AndMakesNoRequestWhenOff()
    {
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Recognizer(new Server(HttpStatusCode.OK, """{"requestId":"r"}""")).RecognizeAsync(new VocabPhoto(Png, "image/png")));
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Recognizer(new Server(HttpStatusCode.OK, """{"blocks":[{"type":"text","lines":[{"text":"a"}]}]}""")).RecognizeAsync(new VocabPhoto(Png, "image/png")));
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Recognizer(new Server(HttpStatusCode.OK, "not json")).RecognizeAsync(new VocabPhoto(Png, "image/png")));

        var off = new Server(HttpStatusCode.OK, RecognizeBody);
        var recognizer = new StructaDocPhotoRecognizer(off, VocabularyPhotoImportOptions.Read(Config([])),
            NullLogger<StructaDocPhotoRecognizer>.Instance);
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() => recognizer.RecognizeAsync(new VocabPhoto(Png, "image/png")));
        Assert.Null(off.Uri);
    }

    [Fact]
    public async Task Lookup_SendsExactSpellingsInBatches_AndKeepsEmptyResults()
    {
        var words = new[] { "belief", "Look up" }.Concat(Enumerable.Range(0, 100).Select(i => $"term{i}")).ToArray();
        var batches = new List<string[]>();
        using var handler = new LookupServer(async (request, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/vocabulary/meanings/lookup", request.RequestUri!.AbsolutePath);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var batch = body.RootElement.GetProperty("words").Deserialize<string[]>()!;
            batches.Add(batch);
            var existing = new
            {
                wordId = "w-lookup", word = "look up", wordKey = "look up", bookId = "b", bookName = "Book",
                meaningId = "m-lookup", partOfSpeech = "phr.", meaning = "查阅；检查", meaningKey = "查阅；检查",
            };
            var items = batch.Select(word => new { word, meanings = word == "Look up" ? new[] { existing } : [] });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new { success = true, data = new { items } }) };
        });
        using var http = new HttpClient(handler);
        var client = new LexarborClient(http, Options.Create(new LexarborOptions { BaseUrl = "https://lexarbor.test" }));

        var result = await client.LookupMeaningsAsync(words, CancellationToken.None);

        Assert.Equal([100, 2], batches.Select(batch => batch.Length));
        Assert.Equal(words, batches.SelectMany(batch => batch));
        Assert.Equal(words.Length, result.Count);
        Assert.Empty(result["belief"]);
        Assert.Equal("m-lookup", Assert.Single(result["Look up"]).MeaningId);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "{}")]
    [InlineData(HttpStatusCode.OK, """{"success":true,"data":{"items":[]}}""")]
    [InlineData(HttpStatusCode.OK, """{"success":true,"data":{"items":[{"word":"beliefs","meanings":[]}]}}""")]
    [InlineData(HttpStatusCode.OK, """{"success":true,"data":{"items":[{"word":"belief"}]}}""")]
    public async Task Lookup_RejectsMissingOrInvalidResponses(HttpStatusCode status, string json)
    {
        var handler = new Server(status, json);
        using var http = handler.CreateClient("");
        var client = new LexarborClient(http, Options.Create(new LexarborOptions { BaseUrl = "https://lexarbor.test" }));

        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => client.LookupMeaningsAsync(["belief"], CancellationToken.None));
    }

    private sealed class LookupServer(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => respond(request, cancellationToken);
    }

    private static StructaDocPhotoRecognizer Recognizer(Server server) => new(server,
        VocabularyPhotoImportOptions.Read(Config(new()
        {
            ["VocabularyPhotoImport:Enabled"] = "true",
            ["VocabularyPhotoImport:BaseUrl"] = "https://structadoc.test",
            ["VocabularyPhotoImport:ApiKey"] = "secret",
        })),
        NullLogger<StructaDocPhotoRecognizer>.Instance);

    private static IConfiguration Config(Dictionary<string, string?> values) => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class Server(HttpStatusCode status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public string? Uri { get; private set; }

        public string? Authorization { get; private set; }

        public string? ContentType { get; private set; }

        public string Body { get; private set; } = string.Empty;

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri!.ToString();
            Authorization = request.Headers.Authorization?.ToString();
            ContentType = request.Content?.Headers.ContentType?.MediaType;
            Body = request.Content is null ? string.Empty : Encoding.UTF8.GetString(await request.Content.ReadAsByteArrayAsync(cancellationToken));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
