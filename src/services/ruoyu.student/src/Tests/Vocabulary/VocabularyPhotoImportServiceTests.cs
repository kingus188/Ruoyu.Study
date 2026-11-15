using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class VocabularyPhotoImportServiceTests : IDisposable
{
    private static readonly VocabPhoto Photo = new([0xFF, 0xD8, 0xFF, 0xE0], "image/jpeg");
    private readonly StudentDbContext _dbContext;
    private readonly Recognizer _recognizer = new();
    private readonly Catalog _catalog = new();
    private readonly VocabularyPhotoImportService _service;
    private readonly Guid _studentId = Guid.NewGuid();

    public VocabularyPhotoImportServiceTests()
    {
        _dbContext = new StudentDbContext(new DbContextOptionsBuilder<StudentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _dbContext.StudentProfiles.Add(new StudentProfileEntity { Id = _studentId, Name = "s" });
        _dbContext.SaveChanges();
        _service = new VocabularyPhotoImportService(new StudentProfileRepository(_dbContext), _recognizer, _catalog);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Preview_BatchesRecognizedSpellings_AndKeepsOneCompleteMeaningForAMiss()
    {
        _recognizer.AddText("1. Belief /bɪˈli:f/ n. 信念；信仰（确信）", "belief", "bank n. 银行", "pear, look up", "recieve v. 收到");
        _catalog.Add("bank", "m-bank", "银行");
        _catalog.Add("bank", "m-riverbank", "河岸");
        _catalog.Add("pear", "m-pear", "梨");
        _catalog.Add("pear", "m-pear-other-book", "梨");
        _catalog.Add("look up", "m-look-up", "查阅");
        _catalog.Add("receive", "m-receive", "收到");

        var candidates = await _service.PreviewAsync(_studentId, Photo);

        Assert.Equal(["Belief", "bank", "pear", "look up", "recieve"], candidates.Select(row => row.Word));
        Assert.Equal<string>(["Belief", "bank", "pear", "look up", "recieve"], Assert.Single(_catalog.Requests));
        Assert.Equal((VocabPhotoCandidateState.New, "n.", "信念；信仰（确信）"),
            (candidates[0].State, candidates[0].PartOfSpeech, candidates[0].Meaning));
        Assert.Equal((VocabPhotoCandidateState.Choose, (string?)null), (candidates[1].State, candidates[1].MeaningId));
        Assert.Equal(["m-bank", "m-riverbank"], candidates[1].Meanings.Select(item => item.MeaningId));
        Assert.Equal("m-pear", candidates[2].MeaningId);
        Assert.Single(candidates[2].Meanings);
        Assert.Equal("m-look-up", candidates[3].MeaningId);
        Assert.Equal((VocabPhotoCandidateState.New, "收到", (string?)null),
            (candidates[4].State, candidates[4].Meaning, candidates[4].Recognized));
        Assert.Empty(_dbContext.VocabNotebookItems);
    }

    [Fact]
    public async Task Preview_DeduplicatesASelectedMeaning_ButKeepsDistinctPrintedRowsForUnlistedWords()
    {
        _recognizer.AddText("apple n. 苹果", "Apple n. 苹果树", "cleave v. 劈开", "CLEAVE vi. 黏附");
        _catalog.Add("apple", "m-apple", "苹果");

        var candidates = await _service.PreviewAsync(_studentId, Photo);

        Assert.Equal(["apple", "cleave", "CLEAVE"], candidates.Select(row => row.Word));
        Assert.Equal<string>(["apple", "cleave"], Assert.Single(_catalog.Requests));
        Assert.Equal(["苹果", "劈开", "黏附"], candidates.Select(row => row.Meaning));
    }

    [Fact]
    public async Task Preview_ReadsTableCellsAndPositionedColumns()
    {
        _recognizer.Blocks.Add(new("title", "Word list", "plain", []));
        _recognizer.Blocks.Add(new("table", """
            <table><tr><th>Word</th><th>Meaning</th></tr>
            <tr><td>1</td><td><b>be</b>lief</td><td>n.</td><td>信念；<br/>信仰（确信）</td></tr>
            <tr><td>2</td><td>careful</td><td>adj. 小心的&amp;仔细的</td></tr></table>
            """, "html", []));
        _recognizer.Blocks.Add(new("text", "", "plain", [
            new("梨", 0.23, 0.6, 0.3, 0.65),
            new("pear", 0.1, 0.6, 0.2, 0.65),
            new("bank n. 银行；河岸", 0.5, 0.605, 0.9, 0.655),
            new("look up", 0.1, 0.67, 0.2, 0.72),
            new("phr. 查阅", 0.23, 0.675, 0.4, 0.725),
            new("；检查", 0.23, 0.73, 0.4, 0.78),
        ]));

        var candidates = await _service.PreviewAsync(_studentId, Photo);

        Assert.Equal(["belief", "careful", "pear", "bank", "look up"], candidates.Select(row => row.Word));
        Assert.Equal(("n.", "信念； 信仰（确信）"), (candidates[0].PartOfSpeech, candidates[0].Meaning));
        Assert.Equal(("adj.", "小心的&仔细的"), (candidates[1].PartOfSpeech, candidates[1].Meaning));
        Assert.Equal(["梨", "银行；河岸", "查阅 ；检查"], candidates.Skip(2).Select(row => row.Meaning));
    }

    [Fact]
    public async Task Preview_SeparatesExplicitEntriesOnOneOcrLine_AndKeepsParallelTranslations()
    {
        _recognizer.AddText("1. belief n. 信念；信仰 | 2. bank n. 银行；河岸 ｜ look up：查阅 3. pear n. 梨");

        var candidates = await _service.PreviewAsync(_studentId, Photo);

        Assert.Equal(["belief", "bank", "look up", "pear"], Assert.Single(_catalog.Requests).AsEnumerable());
        Assert.Equal(["信念；信仰", "银行；河岸", "查阅", "梨"], candidates.Select(row => row.Meaning));
    }

    [Fact]
    public async Task Preview_WithNoEntries_IsEmptyWithoutCatalogLookup()
    {
        _recognizer.Blocks.Add(new("image", null, null, []));
        _recognizer.AddText("12");

        Assert.Empty(await _service.PreviewAsync(_studentId, Photo));
        Assert.Empty(_catalog.Requests);
    }

    [Fact]
    public async Task Preview_RefusesBadInputBeforeRecognition()
    {
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId, new VocabPhoto([1, 2, 3], "image/jpeg")));
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId, new VocabPhoto([], "image/png")));
        await Assert.ThrowsAsync<VocabPhotoInvalidException>(() => _service.PreviewAsync(_studentId,
            new VocabPhoto(new byte[VocabularyPhotoImportService.MaxPhotoBytes + 1], "image/jpeg")));
        await Assert.ThrowsAsync<VocabStudentNotFoundException>(() => _service.PreviewAsync(Guid.NewGuid(), Photo));
        Assert.Equal(0, _recognizer.Calls);
    }

    [Fact]
    public async Task Preview_FailsWholeWhenADependencyIsUnavailable()
    {
        _recognizer.AddText("belief n. 信念");
        _catalog.Unavailable = true;
        await Assert.ThrowsAsync<VocabCatalogUnavailableException>(() => _service.PreviewAsync(_studentId, Photo));

        _recognizer.Unavailable = true;
        await Assert.ThrowsAsync<VocabPhotoImportUnavailableException>(() => _service.PreviewAsync(_studentId, Photo));
    }

    private sealed class Recognizer : IVocabularyPhotoRecognizer
    {
        public List<VocabRecognizedBlock> Blocks { get; } = [];
        public bool Unavailable { get; set; }
        public int Calls { get; private set; }

        public void AddText(params string[] lines) => Blocks.Add(new("text", string.Join('\n', lines), "plain", []));

        public Task<IReadOnlyList<VocabRecognizedBlock>> RecognizeAsync(VocabPhoto photo, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Unavailable) throw new VocabPhotoImportUnavailableException();
            return Task.FromResult<IReadOnlyList<VocabRecognizedBlock>>(Blocks);
        }
    }

    private sealed class Catalog : IVocabularyPhotoCatalog
    {
        private readonly List<VocabCatalogMeaning> _meanings = [];
        public List<string[]> Requests { get; } = [];
        public bool Unavailable { get; set; }

        public void Add(string word, string id, string meaning) =>
            _meanings.Add(new("w-" + word, word, word, null, null, "b", "Book", id, "n.", meaning, meaning));

        public Task<IReadOnlyDictionary<string, IReadOnlyList<VocabCatalogMeaning>>> LookupMeaningsAsync(
            IReadOnlyList<string> words, CancellationToken cancellationToken)
        {
            if (Unavailable) throw new VocabCatalogUnavailableException();
            Requests.Add(words.ToArray());
            return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<VocabCatalogMeaning>>>(
                words.ToDictionary(word => word, word => (IReadOnlyList<VocabCatalogMeaning>)_meanings
                    .Where(item => item.WordKey == word.ToLowerInvariant()).ToArray()));
        }
    }
}
