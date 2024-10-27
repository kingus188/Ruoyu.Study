using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;

namespace Ruoyu.Domain.Study;

public static class MistakeService
{
    public static void Add(RuoyuStudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            dbEngine.Insert(entity, null, tran);
        });
    }

    public static bool Delete(RuoyuStudentDbEngine dbEngine, 
        string mistakeId)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            var entity = dbEngine.Select<MistakeEntity>(mistakeId, null, tran);
            if(entity == null || entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete<MistakeEntity>(mistakeId, null, tran);
            return true;
        });
    }

    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId);
    }
}