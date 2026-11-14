using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// ADR-0027 photo import preview with fake StructaDoc, model and Lexarbor ports: entries are grounded in the recognized
/// text (the model never adds words), Lexarbor's existing meanings are preferred, and nothing is written.
/// </summary>
public sealed class VocabularyPhotoImportServiceTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    private readonly StudentDbContext _dbContext;
    private readonly Recognizer _recognizer = new();
    private readonly Checker _checker = new();
    private readonly Catalog _catalog = new();
    private readonly VocabularyPhotoImportService _service;
    private readonly Guid _studentId = Guid.NewGuid();

    public VocabularyPhotoImportServiceTests()
    {
        _dbContext = new StudentDbContext(new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = _studentId, Name = "s" });
        _dbContext.SaveChanges();
        _service = new VocabularyPhotoImportService(new StudentProfileRepository(_dbContext), _recognizer, _checker, _catalog);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Preview_PrefersExistingMeanings_SplitsDefinitions_AndMarksCorrections()
    {
        _recognizer.Lines("Unit 1 Food", "apple n. 苹果", "bank n. 银行；河岸", "recieve v. 收到", "12");
        _checker.Entries.AddRange([
            new("apple", "apple", "n.", "苹果"),
            new("bank", "bank", "n.", "银行"),
            new("bank", "bank", "n.", "河岸"),
            new("recieve", "receive", "v.", "收到"),
        ]);
        _catalog.Add("apple", "m-apple", "n.", "苹果；苹果树");
        _catalog.Add("applet", "m-applet", "n.", "小程序");
        _catalog.Add("bank", "m-bank", "n.", "银行");
        _checker.Answers[0] = "m-apple";
        _checker.Answers[2] = "m-not-an-option";

        var candidates = await _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg"));

        Assert.Equal(4, candidates.Count);
        var apple = candidates[0];
        Assert.Equal((VocabPhotoCandidateState.Matched, "m-apple", "苹果", (string?)null), (apple.State, apple.MeaningId, apple.Meaning, apple.Recognized));
        Assert.Equal(["m-apple"], apple.Meanings.Select(meaning => meaning.MeaningId));
        Assert.Equal((VocabPhotoCandidateState.Choose, (string?)null), (candidates[1].State, candidates[1].MeaningId));
        Assert.Equal((VocabPhotoCandidateState.Choose, "河岸"), (candidates[2].State, candidates[2].Meaning));
        var receive = candidates[3];
        Assert.Equal((VocabPhotoCandidateState.New, "receive", "recieve", "v."), (receive.State, receive.Word, receive.Recognized, receive.PartOfSpeech));
        Assert.Empty(receive.Meanings);
        // Only words with catalog meanings are asked about, each with its own options.
        Assert.Equal([0, 1, 2], _checker.Questions.Select(question => question.Index));
        Assert.Empty(_dbContext.VocabNotebookItems);
    }

    [Fact]
    public async Task Preview_ResolvesSpellingOnlyEntries_AlongsidePrintedDefinitions()
    {
        _recognizer.Lines("pear, bank, look up, quokka", "apple n. 苹果");
        _checker.Entries.AddRange([
            new("pear", "pear", null, ""),
            new("bank", "bank", null, ""),
            new("look up", "look up", null, ""),
            new("quokka", "quokka", null, ""),
            new("bank", "bank", null, ""),
            new("orange", "orange", null, ""),
            new("apple", "apple", "n.", "苹果"),
        ]);
        _catalog.Add("pear", "m-pear", "n.", "梨");
        _catalog.Add("pear", "m-pear-other-book", "n.", "梨");
        _catalog.Add("bank", "m-bank", "n.", "银行");
        _catalog.Add("bank", "m-riverbank", "n.", "河岸");
        _catalog.Add("look up", "m-look-up", "v.", "查阅");
        _catalog.Add("apple", "m-apple", "n.", "苹果");
        _checker.Answers[1] = "m-bank"; // This index was never sent to the model.
        _checker.Answers[4] = "m-apple";

        var candidates = await _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg"));

        Assert.Equal(["pear", "bank", "look up", "quokka", "apple"], candidates.Select(candidate => candidate.Word));
        Assert.Equal((VocabPhotoCandidateState.Matched, "m-pear", ""), (candidates[0].State, candidates[0].MeaningId, candidates[0].Meaning));
        Assert.Equal((VocabPhotoCandidateState.Choose, (string?)null), (candidates[1].State, candidates[1].MeaningId));
        Assert.Equal(["m-bank", "m-riverbank"], candidates[1].Meanings.Select(meaning => meaning.MeaningId));
        Assert.Equal("m-look-up", candidates[2].MeaningId);
        Assert.Equal((VocabPhotoCandidateState.New, ""), (candidates[3].State, candidates[3].Meaning));
        Assert.Empty(candidates[3].Meanings);
        Assert.Equal("m-apple", candidates[4].MeaningId);
        Assert.Equal(4, Assert.Single(_checker.Questions).Index);
        Assert.Empty(_dbContext.VocabNotebookItems);
    }

    [Fact]
    public async Task Preview_DropsWhatTheModelAdded()
    {
        _recognizer.Lines("apple n. 苹果", "pear n. 梨");
        _checker.Entries.AddRange([
            new("apple", "apple", "n.", "一种水果，味甜多汁"),    // retain the grounded definition below
            new("apple", "apple", "n.", "苹果"),
            new("orange", "orange", "n.", "橙子"),            // not on the photo
            new("pear", "pineapple", "n.", "梨"),             // not a spelling correction
            new("pear", "pear", "n.", "一种水果，味甜多汁"),     // definition not printed
            new("apple", "apple", "n.", "苹果"),              // repeated
        ]);

        var candidates = await _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg"));

        Assert.Equal(["apple", "pear"], candidates.Select(candidate => candidate.Word));
        Assert.Equal(VocabPhotoCandidateState.New, candidates[0].State);
        Assert.Equal("苹果", candidates[0].Meaning);
        Assert.Equal(string.Empty, candidates[1].Meaning);
        Assert.Empty(_checker.Questions);
    }

    [Fact]
    public async Task Preview_ReadsTables()
    {
        _recognizer.Blocks.Add(new VocabRecognizedBlock("table",
            "<table><tr><td>careful</td><td>adj.</td><td>小心的&amp;仔细的</td></tr></table>", "html", []));
        _checker.Entries.Add(new("careful", "careful", "adj.", "小心的"));

        var candidates = await _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg"));

        Assert.Equal("careful", Assert.Single(candidates).Word);
    }

    [Fact]
    public async Task Preview_WithNoText_IsEmpty_WithoutAskingTheModel()
    {
        _recognizer.Blocks.Add(new VocabRecognizedBlock("image", null, null, []));

        Assert.Empty(await _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg")));
        Assert.Equal(0, _checker.Calls);
    }

    [Fact]
    public async Task Preview_RefusesBadInput_BeforeAnyCall()
    {
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId, new VocabPhoto([1, 2, 3, 4], "image/jpeg")));
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId, new VocabPhoto([], "image/png")));
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId,
            new VocabPhoto(new byte[VocabularyPhotoImportService.MaxPhotoBytes + 1], "image/jpeg")));
        await Assert.ThrowsAsync<VocabStudentNotFoundException>(() => _service.PreviewAsync(Guid.NewGuid(), new VocabPhoto(Jpeg, "image/jpeg")));
        Assert.Equal(0, _recognizer.Calls);
    }

    [Fact]
    public async Task Preview_FailsWhole_WhenAPortIsUnavailable()
    {
        _recognizer.Lines("apple n. 苹果");
        _checker.Entries.Add(new("apple", "apple", "n.", "苹果"));
        _catalog.Unavailable = true;
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg")));

        _catalog.Unavailable = false;
        _checker.Unavailable = true;
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() => _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg")));

        _recognizer.Unavailable = true;
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() => _service.PreviewAsync(_studentId, new VocabPhoto(Jpeg, "image/jpeg")));
    }

    private sealed class Recognizer : IVocabularyPhotoRecognizer
    {
        public List<VocabRecognizedBlock> Blocks { get; } = [];

        public bool Unavailable { get; set; }

        public int Calls { get; private set; }

        public void Lines(params string[] lines) => Blocks.Add(new VocabRecognizedBlock("text", string.Join('\n', lines), "plain",
            lines.Select((text, index) => new VocabRecognizedLine(text, 0.1, index * 0.1, 0.9, index * 0.1 + 0.05)).ToList()));

        public Task<IReadOnlyList<VocabRecognizedBlock>> RecognizeAsync(VocabPhoto photo, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Unavailable) throw new VocabPhotoImportUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabRecognizedBlock>>(Blocks);
        }
    }

    private sealed class Checker : IVocabularyPhotoChecker
    {
        public List<VocabPhotoEntry> Entries { get; } = [];

        public Dictionary<int, string?> Answers { get; } = [];

        public List<VocabPhotoMatchQuestion> Questions { get; } = [];

        public bool Unavailable { get; set; }

        public int Calls { get; private set; }

        public Task<IReadOnlyList<VocabPhotoEntry>> StructureAsync(IReadOnlyList<VocabRecognizedBlock> blocks, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Unavailable) throw new VocabPhotoImportUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabPhotoEntry>>(Entries);
        }

        public Task<IReadOnlyDictionary<int, string?>> MatchAsync(IReadOnlyList<VocabPhotoMatchQuestion> questions, CancellationToken cancellationToken = default)
        {
            Calls++;
            Questions.AddRange(questions);
            return Task.FromResult<IReadOnlyDictionary<int, string?>>(Answers);
        }
    }

    private sealed class Catalog : IVocabularyNotebookCatalog
    {
        private readonly List<VocabCatalogMeaning> _meanings = [];

        public bool Unavailable { get; set; }

        public void Add(string word, string meaningId, string? partOfSpeech, string meaning) =>
            _meanings.Add(new VocabCatalogMeaning("w-" + word, word, word, null, null, "book-1", "Book", meaningId, partOfSpeech, meaning, meaning));

        // Like Lexarbor: a prefix search that also lists longer words.
        public Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabCatalogMeaning>>(
                _meanings.Where(meaning => meaning.WordKey.StartsWith(keyword.ToLowerInvariant(), StringComparison.Ordinal)).ToList());
        }

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A preview never submits.");

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A preview never looks submissions up.");
    }
}
