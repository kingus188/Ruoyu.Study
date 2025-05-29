using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Study;

public class VocabularyTable
{
    [DbTableName]
    public const string TableName = "VocabularyTable";

    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    [DbColumnString(Length = 100, AllowUnicode = true)]
    public const string Word = "word"; 
    
    [DbColumnString(Length = 100, AllowUnicode = true, AllowEmpty = true)]
    public const string Phonetic = "phonetic";

    [DbColumnString(Length = 20, AllowEmpty = true)]
    public const string PartOfSpeech = "partOfSpeech";

    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string UpdatedAt = "updatedAt";
}