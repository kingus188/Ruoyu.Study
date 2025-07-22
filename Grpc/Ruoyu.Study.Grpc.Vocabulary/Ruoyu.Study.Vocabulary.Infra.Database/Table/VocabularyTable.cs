using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Table;

public class VocabularyTable
{
    [DbTableName]
    public const string TableName = "VocabularyTable";

    // 主键 (GUID)
    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    [DbColumnString(Length = 100)]
    public const string Word = "word";

    [DbColumnString(Length = 100, AllowUnicode = true)]
    public const string Phonetic = "phonetic";

    [DbColumnString(Length = 50, AllowUnicode = true)]
    public const string PartOfSpeech = "partOfSpeech";

    [DbColumnString(Length = 500, AllowUnicode = true)]
    public const string Meaning = "Meaning";

    [DbColumnString(Length = 1000, AllowUnicode = true, AllowEmpty = true)]
    public const string Example = "Example";

    // 是否多词性多释义
    [DbColumn(Type = DbType.Boolean)]
    public const string MultiMeaning = "multiMeaning";

    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string UpdatedAt = "updatedAt";
}