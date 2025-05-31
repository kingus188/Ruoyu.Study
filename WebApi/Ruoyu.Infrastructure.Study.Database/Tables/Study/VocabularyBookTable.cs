using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Study;

public class VocabularyBookTable
{
    [DbTableName]
    public const string TableName = "VocabularyBookTable";

    // 主键 (GUID)
    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    // 单词本名称 (如"人教版三年级上册")
    [DbColumnString(Length = 200, AllowUnicode = true)]
    public const string BookName = "bookName";

    // 单词本描述 (可选)
    [DbColumnString(Length = 1000, AllowUnicode = true, AllowEmpty = true)]
    public const string Description = "description";

    // 分类标签 (如: 小学/初中/高中, 人教版/牛津版)
    [DbColumn(Type = DbType.Int16, AllowEmpty = true)]
    public const string Category = "category";

    // 教育阶段 (学前/小学/初中/高中/大学)
    [DbColumn(Type = DbType.Int16, AllowEmpty = true)]
    public const string EducationLevel = "educationLevel";

    // 年级 (1=一年级...12=高三)
    [DbColumn(Type = DbType.Int16, AllowEmpty = true)]
    public const string Grade = "grade";

    // 创建信息
    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    // 更新信息
    [DbColumn(Type = DbType.DateTime, AllowEmpty = true)]
    public const string UpdatedAt = "updatedAt";
}