using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Study;

public class VocabularyBookEntryTable
{
    [DbTableName]
    public const string TableName = "VocabularyBookEntryTable";

    // 复合主键 (单词本ID + 单词ID)
    [DbColumnString(Length = 36)]
    public const string BookId = "bookId";

    // 复合主键 (单词本ID + 单词ID)
    [DbColumnString(Length = 36)]
    public const string WordId = "wordId";

    // 单词在单词本中的排序
    [DbColumn(Type = DbType.Int32)]
    public const string SortOrder = "sortOrder";

    // 加入时间
    [DbColumn(Type = DbType.DateTime)]
    public const string AddedAt = "addedAt";
}