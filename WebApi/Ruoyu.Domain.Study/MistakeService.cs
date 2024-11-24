using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static partial class MistakeService
{
    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId);
    }

    public static void Add(StudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            // 首先获取学生信息
            var stu = 

            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            dbEngine.Insert(entity, null, tran);
        });
    }

    public static bool Delete(StudentDbEngine dbEngine, 
        string mistakeId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var where = WhereConditions.Create<MistakeEntity>(mistakeId, out var tableName);
            var entity = dbEngine.Select<MistakeEntity>(where, null, null, tran).FirstOrDefault();
            if(entity == null || entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete(tableName, where, null, tran);
            return true;
        });
    }
}