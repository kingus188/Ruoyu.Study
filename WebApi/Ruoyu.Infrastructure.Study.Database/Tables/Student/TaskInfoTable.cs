using Qz.Infra.Database.Table;
using System.Data;

namespace Ruoyu.Infrastructure.Study.Database.Tables.Student;

public static class TaskInfoTable
{
    [DbTableName]
    public const string TableName = "TaskInfoTable";

    [DbPrimaryKeyString]
    public const string TaskId = "taskId";

    [DbColumn(Type = DbType.Int16)]
    public const string Subject = "subject";

    [DbColumn(Type = DbType.Int16)]
    public const string Grade = "grade";

    [DbColumn(Type = DbType.DateTime)]
    public const string AssignedDate = "assignedDate";
}