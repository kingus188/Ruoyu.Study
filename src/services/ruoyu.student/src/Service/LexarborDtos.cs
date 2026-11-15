using System.Text.Json.Serialization;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

/// <summary>Lexarbor 词书（字段与 Lexarbor VocabularyBookDto 一致，camelCase JSON）。</summary>
public sealed record LexarborBook(
    string Id,
    string BookName,
    string? Description,
    string? Category,
    string? EducationLevel,
    string? Grade,
    string? Publisher,
    int? DisplayOrder,
    bool? Status,
    string? IconUrl);

/// <summary>启用词书的一个单元；wordCount/meaningCount 按去重释义/单词计数。</summary>
public sealed record LexarborUnit(string Id, int Number, string? Title, int WordCount, int MeaningCount);

/// <summary>词条在范围内的一个位置；Section/EntryKind 为空表示未分节/未分类。</summary>
public sealed record LexarborEntryPosition(string UnitId, int UnitNumber, string? Section, string? EntryKind);

/// <summary>词条（词义粒度）。NormalizedWord/MeaningKey 为服务端 lower(trim(...)) 比较键，视为不透明值。</summary>
public sealed record LexarborEntry(
    string WordId,
    string Word,
    string NormalizedWord,
    string? PhoneticUk,
    string? PhoneticUs,
    string MeaningId,
    string? PartOfSpeech,
    string Meaning,
    string MeaningKey,
    string? Example,
    List<LexarborEntryPosition> Positions);

/// <summary>词条分页：totalCount 为范围内释义数，wordCount 为去重单词数，每页都返回。</summary>
public sealed record LexarborEntryPage(
    List<LexarborEntry> Items,
    int TotalPage,
    int TotalCount,
    int WordCount);

/// <summary>
/// On-demand question request (Lexarbor POST /api/vocabulary/learning-question). Mode is exactly
/// "new" or "review"; MeaningId selects the meaning; UnitId limits choice candidates to that unit;
/// SameEntryKind=true keeps choice candidates of the same entry kind as the target.
/// </summary>
public sealed record LexarborLearningQuestionRequest(
    string WordId,
    string BookId,
    string MeaningId,
    string Mode,
    string? UnitId,
    bool? SameEntryKind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VocabQuestionRelation? Relation = null);

/// <summary>Lexarbor 信封的内层数据容器（books / units 列表）。</summary>
internal sealed record LexarborBookList(List<LexarborBook> Books);

internal sealed record LexarborUnitList(List<LexarborUnit> Units);
