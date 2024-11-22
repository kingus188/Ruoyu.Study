using Qz.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Question;

public class OptionsTable
{
    [DbTableName]
    public const string TableName = "OptionsTable";

    [DbPrimaryKeyString]
    public const string Id = "id";

    [DbColumnString]
    public const string QuestionId = "questionId";

    [DbColumnString(Length = 300, AllowUnicode = true)]
    public const string Content = "content";

    [DbColumn(Type = DbType.Boolean)]
    public const string IsCorrect = "isCorrect";
}