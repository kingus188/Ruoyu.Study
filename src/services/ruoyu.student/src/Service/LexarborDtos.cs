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
/// 出题请求（Lexarbor POST /api/vocabulary/question，#240）。MeaningId 命中所问词义；
/// UnitId 限定干扰项来源单元（须属该书）；SameEntryKind=true 时干扰项与所问词义同类
/// （未分类词条由词库侧按单词处理）。
/// </summary>
public sealed record LexarborQuestionRequest(
    string WordId,
    string BookId,
    bool? ChineseToEnglish,
    string? MeaningId,
    string? UnitId,
    bool? SameEntryKind);

/// <summary>出题响应的一个选项。IsCorrect 由 Lexarbor 明文返回，仅用于服务端落库，绝不外发。</summary>
public sealed record LexarborQuestionOption(
    string Meaning,
    bool IsCorrect,
    string WordId,
    string? MeaningId);

/// <summary>
/// 出题响应。Word 为题干文本（英译中 = 单词原文，中译英 = 所问中文释义）；
/// 选项 Meaning 为选项文本（英译中选项为释义、中译英选项为单词）。
/// </summary>
public sealed record LexarborQuestion(
    string Word,
    string WordId,
    string MeaningId,
    bool ChineseToEnglish,
    IReadOnlyList<LexarborQuestionOption> Options);

/// <summary>Lexarbor 信封的内层数据容器（books / units 列表）。</summary>
internal sealed record LexarborBookList(List<LexarborBook> Books);

internal sealed record LexarborUnitList(List<LexarborUnit> Units);
