using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Table;

public class VocabularyBookTable
{
    [DbTableName]
    public const string TableName = "VocabularyBookTable";

    // 主键 (GUID)
    [DbPrimaryKeyString(Length = 36)]
    public const string Id = "id";

    // 单词本名称（如“英语（三年级起点）”）
    [DbColumnString(Length = 200, AllowUnicode = true)]
    public const string BookName = "bookName";

    // 单词本描述（可选）
    [DbColumnString(Length = 1000, AllowUnicode = true, AllowEmpty = true)]
    public const string Description = "description";

    // 出版社 / 版本（如“人教版”、“外研社”）
    [DbColumnString(Length = 100, AllowUnicode = true, AllowEmpty = true)]
    public const string Publisher = "publisher";

    // 教育阶段（学前、小学、初中、高中、大学）
    [DbColumnString(Length = 20, AllowUnicode = true, AllowEmpty = true)]
    public const string EducationLevel = "educationLevel";

    // 年级（1、2…12 或“初一”“高三”均可）
    [DbColumnString(Length = 20, AllowUnicode = true, AllowEmpty = true)]
    public const string Grade = "grade";

    // 分类标签（保留，可按需要自由填写，如“小学-人教版”）
    [DbColumnString(Length = 50, AllowUnicode = true, AllowEmpty = true)]
    public const string Category = "category";

    // 展示排序（值越小越靠前）
    [DbColumn(Type = DbType.Int16)]
    public const string DisplayOrder = "displayOrder";

    // 状态：0=正常 1=下线
    [DbColumn(Type = DbType.Boolean)]
    public const string Status = "status";

    // 封面图 URL
    [DbColumnString(Length = 500, AllowEmpty = true)]
    public const string IconUrl = "iconUrl";

    // 创建信息
    [DbColumn(Type = DbType.DateTime)]
    public const string CreatedAt = "createdAt";

    // 更新信息
    [DbColumn(Type = DbType.DateTime)]
    public const string UpdatedAt = "updatedAt";
}