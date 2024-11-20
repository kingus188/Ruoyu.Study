using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.App.Study.Dto;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

partial class MistakeService
{
    /// <summary>
    /// 获取所有学生的待审核错题
    /// </summary>
    /// <param name="getStudentDb"></param>
    /// <returns></returns>
    public static Dictionary<string, List<MistakeEntity>> AllReviewTask(
        Func<string, StudentDbEngine> getStudentDb)
    {
        return AllStudentMistake(getStudentDb, studentDbEngine =>
        {
            var where = new WhereConditions();
            where.AddIsNull(MistakeTable.LibId);
            where.AddIsNull(MistakeTable.Comments);
            where.Add(MistakeTable.ReadyToLib, false);
            return SelectMistake(studentDbEngine, where);
        });
    }

    /// <summary>
    /// 获取所有待同步错题
    /// </summary>
    /// <param name="getStudentDb"></param>
    /// <returns></returns>
    public static Dictionary<string, List<MistakeEntity>> AllUnarchivedMistake(
        Func<string, StudentDbEngine> getStudentDb)
    {
        return AllStudentMistake(getStudentDb, studentDbEngine =>
        {
            var where = new WhereConditions();
            where.AddIsNull(MistakeTable.LibId);
            where.Add(MistakeTable.ReadyToLib, true);
            return SelectMistake(studentDbEngine, where);
        });
    }

    /// <summary>
    /// 添加审核错题任务到主库
    /// </summary>
    /// <param name="dbEngine"></param>
    /// <param name="tran"></param>
    /// <param name="entity"></param>
    public static void AddReviewMistakeEntity(MainDbEngine dbEngine, IDbTransaction tran,
        ReviewMistakeEntity entity)
    {
        var where = new WhereConditions();
        where.Add(ReviewMistakeTable.StudentId, entity.StudentId);
        where.Add(ReviewMistakeTable.MistakeId, entity.MistakeId);
        if (!dbEngine.Exist(ReviewMistakeTable.TableName, where, null, tran))
        {
            entity.Id = Guid.NewGuid().ToString();
            dbEngine.Insert(entity, null, tran);
        }
    }

    public static void SetReviewResult(MainDbEngine mainDb, StudentDbEngine stuDb, 
        SetSyncFlagDto request, string studentId)
    {
        mainDb.Executor.Transaction(tran =>
        {
            var reviewTask = mainDb.Select<ReviewMistakeEntity>(request.ReviewId, null, tran).FirstOrDefault();
            if (reviewTask != null)
            {
                SetMistakeStatus(stuDb, request, reviewTask);

                var where = new WhereConditions();
                where.Add(ReviewMistakeTable.MistakeId, reviewTask.MistakeId);
                where.Add(ReviewMistakeTable.Subject, reviewTask.Subject);
                mainDb.Delete(ReviewMistakeTable.TableName, where, null, tran);
            }
        });
    }

    private static Dictionary<string, List<MistakeEntity>> AllStudentMistake(
        Func<string, StudentDbEngine> getStudentDb,
        Func<StudentDbEngine, List<MistakeEntity>> getMistake)
    {
        var ruoyuDb = DbContainer.Get<RuoyuDbEngine>();
        var students = ruoyuDb.GetAllStudents();

        var allMistake = new Dictionary<string, List<MistakeEntity>>();
        foreach (var student in students)
        {
            var stuDb = getStudentDb(student.Id);
            if(stuDb == null)
            {
                continue;
            }

            var mistakes = getMistake(stuDb);
            if (mistakes is { Count: > 0 })
            {
                allMistake[student.Id] = mistakes;
            }
        }

        return allMistake;
    }

    private static List<MistakeEntity> SelectMistake(StudentDbEngine dbEngine, WhereConditions where)
    {
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.Id);
        columns.AddSelect(MistakeTable.Subject);
        columns.AddSelect(MistakeTable.ReadyToLib);
        return dbEngine.Select<MistakeEntity>(where, null, columns);
    }

    private static void SetMistakeStatus(StudentDbEngine stuDb, 
        SetSyncFlagDto request, ReviewMistakeEntity reviewTask)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, reviewTask.MistakeId);

        var input = new InputValues();
        input.Add(MistakeTable.ReadyToLib, request.Pass);
        if (request.Pass)
        {
            input.AddNull(MistakeTable.Comments);
        }
        else if (string.IsNullOrEmpty(request.Comments))
        {
            input.Add(MistakeTable.Comments, "图片内容不正确");
        }
        else
        {
            input.Add(MistakeTable.Comments, request.Comments);
        }

        stuDb.Update(MistakeTable.TableName, input, where);
    }
}