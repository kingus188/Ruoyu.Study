using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Table;

public class VocabularyMeaningTable
{
    [DbTableName]
    public const string TableName = "VocabularyMeaningTable";

    // 主键 (GUID)
    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    // ForeignKey 单词ID (GUID)
    [DbColumnString(Length = 36)]
    public const string VocabularyId = "vocabularyId";

    // ForeignKey 单词本ID (GUID)
    [DbColumnString(Length = 36)]
    public const string BookId = "bookId";

    [DbColumnString(Length = 50, AllowUnicode = true)]
    public const string PartOfSpeech = "partOfSpeech";

    [DbColumnString(Length = 500, AllowUnicode = true)]
    public const string Meaning = "meaning";

    [DbColumnString(Length = 1000, AllowUnicode = true, AllowEmpty = true)]
    public const string Example = "example";

    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string UpdatedAt = "updatedAt";
}