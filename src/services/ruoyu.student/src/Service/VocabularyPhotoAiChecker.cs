using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Ai;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// The photo import model check through the configured OpenAI-compatible endpoint (ADR-0027). The model receives
/// recognized text and catalog meanings only: no image and no student identity. It answers JSON; a failed call, a
/// timeout or an answer that is not the expected JSON is VocabPhotoImportUnavailableException, never a partial result.
/// Debug logs contain bounded previews of the OCR input and model message content. Accepted entry counts are logged at Information.
/// </summary>
public sealed class VocabularyPhotoAiChecker : IVocabularyPhotoChecker
{
    private const int DiagnosticTextLimit = 4000;

    private const string StructurePrompt = """
        下面是照片经过文字识别（OCR）得到的内容，按阅读顺序给出；每行前面的方括号是该行在图片上的位置（y 从上到下、x 从左到右，取值 0 到 1），表格以 HTML 给出。
        英文单词或短语可能单独出现，也可能带词性（如 n. / v. / adj.）或中文释义。识别单列、多栏、表格、同一行里用序号或分隔符列出的多个词，以及只有部分词带中文释义的混合列表。保持短语完整。根据布局对应词和释义，只有关系明确时才配对。
        请把它整理成词条，规则：
        1. 一个释义一条：同一行列了几个释义（如「n. 银行；河岸」）就拆成几条，单词与词性相同；不同词性的释义分别带各自的词性。
        2. recognized 填照片上印的拼写（照抄识别结果）；word 填改正明显识别错误后的拼写（如 recieve → receive），没有错误就与 recognized 相同。
        3. 去掉不是词条的内容：标题、页码、单元名、说明文字、音标、例句、序号。
        4. 只能整理和改正识别出的内容，不得添加照片上没有的单词或释义。只有英文拼写、没有对应中文释义的词条也要输出，meaning 填 null，不要翻译或猜测。
        5. partOfSpeech 没有就填 null；有中文释义时，meaning 只填释义本身，不带词性和序号。
        只输出一个 JSON 对象，不要任何其他文字，格式：{"entries":[{"recognized":"...","word":"...","partOfSpeech":"n." 或 null,"meaning":"..." 或 null}]}
        """;

    private const string MatchPrompt = """
        下面每一项是单词表上印的一个英文词条和它的中文释义，以及词库里这个词已有的释义（options）。
        对每一项判断：哪一个已有释义和印的释义是同一个意思（措辞可以不同，词性应当相符）；没有一个明确是同一个意思就填 null，拿不准也填 null。
        只能从该项自己的 options 里选 id。
        只输出一个 JSON 对象，不要任何其他文字，格式：{"matches":[{"index":0,"meaningId":"..." 或 null}]}
        """;

    private readonly OpenAiCompatibleClient? _client;
    private readonly VocabularyPhotoImportAiOptions _options;
    private readonly ILogger<VocabularyPhotoAiChecker> _logger;

    public VocabularyPhotoAiChecker(OpenAiCompatibleClient? client, VocabularyPhotoImportAiOptions options, ILogger<VocabularyPhotoAiChecker> logger)
    {
        _client = client;
        _options = options;
        _logger = logger;
    }

    public async Task<IReadOnlyList<VocabPhotoEntry>> StructureAsync(IReadOnlyList<VocabRecognizedBlock> blocks, CancellationToken cancellationToken = default)
    {
        var content = Render(blocks);
        LogDiagnosticText("OCR input", content);
        var answer = await AskAsync("structure", StructurePrompt, content, cancellationToken).ConfigureAwait(false);
        if (answer["entries"] is not JsonArray entries) throw Unreadable("entries");
        var result = new List<VocabPhotoEntry>();
        foreach (var node in entries)
        {
            if (node is not JsonObject entry) throw Unreadable("entry");
            var recognized = Text(entry, "recognized");
            var word = Text(entry, "word");
            if (recognized is null || word is null) continue;
            var meaning = Text(entry, "meaning") ?? string.Empty;
            result.Add(new VocabPhotoEntry(recognized, word, Text(entry, "partOfSpeech"), meaning));
        }

        _logger.LogInformation("Vocabulary photo check structured {Count} entries.", result.Count);
        _logger.LogDebug("Vocabulary photo check saw {EntryCount} entries and skipped {SkippedCount} with missing recognized text or spelling.",
            entries.Count, entries.Count - result.Count);
        return result;
    }

    public async Task<IReadOnlyDictionary<int, string?>> MatchAsync(IReadOnlyList<VocabPhotoMatchQuestion> questions, CancellationToken cancellationToken = default)
    {
        var items = new JsonArray();
        foreach (var question in questions)
        {
            var options = new JsonArray();
            foreach (var meaning in question.Meanings)
                options.Add(new JsonObject { ["id"] = meaning.MeaningId, ["partOfSpeech"] = meaning.PartOfSpeech, ["meaning"] = meaning.Meaning });
            items.Add(new JsonObject
            {
                ["index"] = question.Index,
                ["word"] = question.Word,
                ["partOfSpeech"] = question.PartOfSpeech,
                ["meaning"] = question.Meaning,
                ["options"] = options,
            });
        }

        var answer = await AskAsync("match", MatchPrompt, items.ToJsonString(Json), cancellationToken).ConfigureAwait(false);
        if (answer["matches"] is not JsonArray matches) throw Unreadable("matches");
        var result = new Dictionary<int, string?>();
        foreach (var node in matches)
        {
            if (node is not JsonObject match || match["index"] is not JsonValue index || !index.TryGetValue<int>(out var number)) continue;
            result[number] = Text(match, "meaningId");
        }

        return result;
    }

    /// <summary>Recognized blocks as plain text: each line with its position, tables as HTML.</summary>
    internal static string Render(IReadOnlyList<VocabRecognizedBlock> blocks)
    {
        var builder = new StringBuilder();
        foreach (var block in blocks)
        {
            if (block.ContentFormat == "html" && block.Content is { } html)
            {
                builder.Append("[表格]\n").Append(html).Append('\n');
                continue;
            }

            if (block.Lines.Count == 0)
            {
                if (!string.IsNullOrWhiteSpace(block.Content)) builder.Append(block.Content).Append('\n');
                continue;
            }

            foreach (var line in block.Lines)
                builder.Append(CultureInfo.InvariantCulture, $"[y={line.Y0:0.000}-{line.Y1:0.000} x={line.X0:0.000}-{line.X1:0.000}] ")
                    .Append(line.Text).Append('\n');
        }

        return builder.ToString();
    }

    private async Task<JsonObject> AskAsync(string phase, string instructions, string content, CancellationToken cancellationToken)
    {
        if (_client is null) throw new VocabPhotoImportUnavailableException("The photo import model is not configured.");
        var body = new
        {
            model = _options.Model,
            temperature = 0,
            max_tokens = 8000,
            messages = new object[]
            {
                new { role = "system", content = instructions },
                new { role = "user", content },
            },
        };

        string raw;
        try
        {
            raw = await _client.CallAsync(body, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            _logger.LogWarning("Vocabulary photo check failed: {Error}.", error.GetType().Name);
            throw new VocabPhotoImportUnavailableException();
        }

        try
        {
            var answer = JsonSerializer.Deserialize<OpenAiApiResponse>(raw)?.Choices?.FirstOrDefault()?.Message?.Content;
            if (answer is not null) LogDiagnosticText(phase + " answer", answer);
            if (Parse(answer) is { } parsed) return parsed;
        }
        catch (JsonException)
        {
            // The provider's response or the JSON object inside its message could not be read.
        }
        throw Unreadable("answer");
    }

    /// <summary>The first JSON object in the model's message; code fences and a preamble are tolerated.</summary>
    private static JsonObject? Parse(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        return start < 0 || end <= start ? null : JsonNode.Parse(content[start..(end + 1)]) as JsonObject;
    }

    private void LogDiagnosticText(string kind, string content)
    {
        if (!_logger.IsEnabled(LogLevel.Debug)) return;
        var length = Math.Min(content.Length, DiagnosticTextLimit);
        if (length < content.Length && char.IsHighSurrogate(content[length - 1])) length--;
        _logger.LogDebug("Vocabulary photo check {Kind} ({Length} chars): {Text}", kind, content.Length, content[..length]);
    }

    private static string? Text(JsonObject node, string name) =>
        node[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private VocabPhotoImportUnavailableException Unreadable(string part)
    {
        _logger.LogWarning("Vocabulary photo check answered without a readable {Part}.", part);
        return new VocabPhotoImportUnavailableException();
    }

    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
