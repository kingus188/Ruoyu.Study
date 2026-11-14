using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Common.Ai;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Photo import adapters (ADR-0027): the settings snapshot, the StructaDoc image recognition client (StructaDoc
/// ADR-0015 contract, v0.1.14-rc.1) and the model check's request and answer handling.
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
        var ai = new VocabularyPhotoImportAiOptions();
        Assert.False(VocabularyPhotoImportOptions.Read(Config([]), ai).Enabled);
        Assert.False(VocabularyPhotoImportOptions.Read(Config(new() { ["VocabularyPhotoImport:Enabled"] = "false" }), ai).Enabled);
        Assert.Contains("Enabled", Assert.Throws<InvalidOperationException>(() =>
            VocabularyPhotoImportOptions.Read(Config(new() { ["VocabularyPhotoImport:Enabled"] = "yes" }), ai)).Message);

        var enabled = new Dictionary<string, string?>
        {
            ["VocabularyPhotoImport:Enabled"] = "true",
            ["VocabularyPhotoImport:BaseUrl"] = "https://structadoc.test/",
            ["VocabularyPhotoImport:ApiKey"] = "secret",
        };
        Assert.Contains("BaseUrl", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:BaseUrl"] = "https://user:pw@structadoc.test" }), Usable())).Message);
        Assert.Contains("ApiKey", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:ApiKey"] = " " }), Usable())).Message);
        Assert.Contains("RecognitionBudgetSeconds", Assert.Throws<InvalidOperationException>(() => VocabularyPhotoImportOptions.Read(
            Config(new(enabled) { ["VocabularyPhotoImport:RecognitionBudgetSeconds"] = "0" }), Usable())).Message);
        Assert.Contains(VocabularyPhotoImportAiOptions.SectionName, Assert.Throws<InvalidOperationException>(() =>
            VocabularyPhotoImportOptions.Read(Config(enabled), ai)).Message);

        var options = VocabularyPhotoImportOptions.Read(Config(enabled), Usable());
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
        var recognizer = new StructaDocPhotoRecognizer(off, VocabularyPhotoImportOptions.Read(Config([]), new VocabularyPhotoImportAiOptions()),
            NullLogger<StructaDocPhotoRecognizer>.Instance);
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() => recognizer.RecognizeAsync(new VocabPhoto(Png, "image/png")));
        Assert.Null(off.Uri);
    }

    [Fact]
    public async Task Checker_SendsOnlyRecognizedText_AndReadsEntries()
    {
        var model = new Server(HttpStatusCode.OK, Completion("""
            好的，结果如下：
            ```json
            {"entries":[{"recognized":"recieve","word":"receive","partOfSpeech":"v.","meaning":"收到"},
                        {"recognized":"bank","word":"bank","partOfSpeech":null,"meaning":"银行"},
                        {"recognized":"pear","word":"pear","meaning":null},
                        {"recognized":"look up","word":"look up"},
                        {"recognized":"","word":"x","meaning":"y"}]}
            ```
            """));
        var checker = Checker(model);
        var blocks = new List<VocabRecognizedBlock>
        {
            new("text", "recieve v. 收到", "plain", [new("recieve v. 收到", 0.1, 0.2, 0.8, 0.25)]),
            new("table", "<table><tr><td>bank</td><td>银行</td></tr></table>", "html", []),
            new("text", "pear, look up", "plain", []),
        };

        var entries = await checker.StructureAsync(blocks);

        Assert.Equal([
            new VocabPhotoEntry("recieve", "receive", "v.", "收到"),
            new VocabPhotoEntry("bank", "bank", null, "银行"),
            new VocabPhotoEntry("pear", "pear", null, ""),
            new VocabPhotoEntry("look up", "look up", null, ""),
        ], entries);
        Assert.Equal("https://model.test/v1/chat/completions", model.Uri);
        using var request = JsonDocument.Parse(model.Body);
        Assert.Equal("test-model", request.RootElement.GetProperty("model").GetString());
        var user = request.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!;
        Assert.Contains("[y=0.200-0.250 x=0.100-0.800] recieve v. 收到", user);
        Assert.Contains("<table><tr><td>bank</td><td>银行</td></tr></table>", user);
    }

    [Fact]
    public async Task Checker_MatchesByIndex()
    {
        var model = new Server(HttpStatusCode.OK, Completion("""{"matches":[{"index":0,"meaningId":"m-1"},{"index":2,"meaningId":null},{"index":"x"}]}"""));
        var question = new VocabPhotoMatchQuestion(0, "bank", "n.", "银行",
            [new VocabCatalogMeaning("w", "bank", "bank", null, null, "b", "Book", "m-1", "n.", "银行；储蓄所", "银行；储蓄所")]);

        var answers = await Checker(model).MatchAsync([question]);

        Assert.Equal("m-1", answers[0]);
        Assert.Null(answers[2]);
        using var request = JsonDocument.Parse(model.Body);
        var sent = JsonDocument.Parse(request.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!).RootElement[0];
        Assert.Equal(("bank", "银行", "m-1", "银行；储蓄所"), (sent.GetProperty("word").GetString(), sent.GetProperty("meaning").GetString(),
            sent.GetProperty("options")[0].GetProperty("id").GetString(), sent.GetProperty("options")[0].GetProperty("meaning").GetString()));
    }

    [Theory]
    [InlineData("[]", 0)]
    [InlineData("[{\"recognized\":\" \",\"word\":\"pear\"},{\"recognized\":\"apple\"}]", 2)]
    public async Task Checker_DebugDistinguishesEmptyEntriesFromSkippedEntries(string entries, int skipped)
    {
        var logs = new CaptureLogger(LogLevel.Debug);
        var checker = Checker(new Server(HttpStatusCode.OK, Completion("{\"entries\":" + entries + "}")), logs);

        Assert.Empty(await checker.StructureAsync([]));

        Assert.Contains((LogLevel.Information, "Vocabulary photo check structured 0 entries."), logs.Messages);
        Assert.Contains((LogLevel.Debug,
            $"Vocabulary photo check saw {skipped} entries and skipped {skipped} with missing recognized text or spelling."), logs.Messages);
    }

    [Fact]
    public async Task Checker_LogsOnlyBoundedOcrAndModelMessageContentAtDebug()
    {
        var ocr = new string('中', 3999) + "𠀀OCR tail";
        var answer = new string('a', 4100) + "{\"entries\":[]}";
        var blocks = new VocabRecognizedBlock[] { new("text", ocr, "plain", []) };
        var raw = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = answer, reasoning_content = "hidden reasoning" } } } });
        var debug = new CaptureLogger(LogLevel.Debug);
        var normal = new CaptureLogger(LogLevel.Information);

        Assert.Empty(await Checker(new Server(HttpStatusCode.OK, raw), debug).StructureAsync(blocks));
        Assert.Empty(await Checker(new Server(HttpStatusCode.OK, raw), normal).StructureAsync(blocks));

        Assert.Contains((LogLevel.Debug, $"Vocabulary photo check OCR input ({ocr.Length + 1} chars): {ocr[..3999]}"), debug.Messages);
        Assert.Contains((LogLevel.Debug, $"Vocabulary photo check structure answer ({answer.Length} chars): {answer[..4000]}"), debug.Messages);
        Assert.DoesNotContain(debug.Messages, log => log.Message.Contains("hidden reasoning", StringComparison.Ordinal));
        Assert.Equal([(LogLevel.Information, "Vocabulary photo check structured 0 entries.")], normal.Messages);
    }

    [Fact]
    public async Task Checker_LogsMatchAndUnreadableModelMessagesAtDebug()
    {
        const string match = "{\"matches\":[]}";
        const string unreadable = "No JSON answer";
        var logs = new CaptureLogger(LogLevel.Debug);

        await Checker(new Server(HttpStatusCode.OK, Completion(match)), logs).MatchAsync([]);
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(
            () => Checker(new Server(HttpStatusCode.OK, Completion(unreadable)), logs).StructureAsync([]));

        Assert.Contains((LogLevel.Debug, $"Vocabulary photo check match answer ({match.Length} chars): {match}"), logs.Messages);
        Assert.Contains((LogLevel.Debug, $"Vocabulary photo check structure answer ({unreadable.Length} chars): {unreadable}"), logs.Messages);
    }

    [Fact]
    public async Task Checker_FailsWhole_OnAnUnreadableAnswer_OrAFailedCall()
    {
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Checker(new Server(HttpStatusCode.OK, Completion("没有找到词条"))).StructureAsync([]));
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Checker(new Server(HttpStatusCode.OK, Completion("""{"items":[]}"""))).StructureAsync([]));
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            Checker(new Server(HttpStatusCode.InternalServerError, "{}")).StructureAsync([]));
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() =>
            new VocabularyPhotoAiChecker(null, Usable(), NullLogger<VocabularyPhotoAiChecker>.Instance).StructureAsync([]));
    }

    private static StructaDocPhotoRecognizer Recognizer(Server server) => new(server,
        VocabularyPhotoImportOptions.Read(Config(new()
        {
            ["VocabularyPhotoImport:Enabled"] = "true",
            ["VocabularyPhotoImport:BaseUrl"] = "https://structadoc.test",
            ["VocabularyPhotoImport:ApiKey"] = "secret",
        }), Usable()),
        NullLogger<StructaDocPhotoRecognizer>.Instance);

    private static VocabularyPhotoAiChecker Checker(Server server, ILogger<VocabularyPhotoAiChecker>? logger = null)
    {
        var options = Usable();
        return new VocabularyPhotoAiChecker(new OpenAiCompatibleClient(server.CreateClient(""), options, NullLogger.Instance), options,
            logger ?? NullLogger<VocabularyPhotoAiChecker>.Instance);
    }

    private sealed class CaptureLogger(LogLevel minimum) : ILogger<VocabularyPhotoAiChecker>
    {
        public List<(LogLevel Level, string Message)> Messages { get; } = [];

        public bool IsEnabled(LogLevel logLevel) => logLevel >= minimum;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Messages.Add((logLevel, formatter(state, exception)));
        }
    }

    private static VocabularyPhotoImportAiOptions Usable() => new() { ApiKey = "model-key", BaseUrl = "https://model.test/v1", Model = "test-model" };

    private static string Completion(string content) =>
        JsonSerializer.Serialize(new { choices = new[] { new { message = new { role = "assistant", content } } } });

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
