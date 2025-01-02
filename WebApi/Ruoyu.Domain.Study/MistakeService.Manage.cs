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
    public delegate StudentDbEngine GetStudentDb(string stuId);

    /// <summary>
    /// 获取所有学生的待审核错题
    /// </summary>
    /// <param name="getStudentDb"></param>
    /// <returns></returns>
    public static Dictionary<string, List<MistakeEntity>> AllNeedReviewMistake(
        GetStudentDb getStudentDb)
    {
        return AllStudentMistake(getStudentDb, stuDbEngine =>
        {
            var where = new WhereConditions();
            where.AddIsNull(MistakeTable.LibId);
            where.AddIsNull(MistakeTable.Comments);
            where.Add(MistakeTable.ReadyToLib, false);
            return stuDbEngine.SelectMistake(where);
        });
    }

    /// <summary>
    /// 获取所有待同步错题
    /// </summary>
    /// <param name="getStudentDb"></param>
    /// <returns></returns>
    public static Dictionary<string, List<MistakeEntity>> AllUnarchivedMistake(
        GetStudentDb getStudentDb)
    {
        return AllStudentMistake(getStudentDb, stuDbEngine =>
        {
            var where = new WhereConditions();
            where.AddIsNull(MistakeTable.LibId);
            where.Add(MistakeTable.ReadyToLib, true);
            return stuDbEngine.SelectMistake(where);
        });
    }

    /// <summary>
    /// 添加审核错题任务到主库
    /// </summary>
    /// <param name="dbEngine"></param>
    /// <param name="tran"></param>
    /// <param name="entity"></param>
    public static void AddReviewMistakeEntity(this StudyDbEngine dbEngine, IDbTransaction tran,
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

    public static void SetReviewResult(this StudyDbEngine mainDb, StudentDbEngine stuDb, 
        SetSyncFlagDto data, string studentId)
    {
        mainDb.Executor.Execute(con =>
        {
            // 这里无法使用事务，因为是调用不同的数据库
            var reviewTask = mainDb.Select<ReviewMistakeEntity>(data.ReviewId, con).FirstOrDefault();
            if (reviewTask != null)
            {
                // 这里也不能共享con链接
                stuDb.SetMistakeStatus(reviewTask.MistakeId, data.Pass, data.Comments);

                var where = new WhereConditions();
                where.Add(ReviewMistakeTable.MistakeId, reviewTask.MistakeId);
                where.Add(ReviewMistakeTable.Subject, reviewTask.Subject);
                mainDb.Delete(ReviewMistakeTable.TableName, where, con);
            }
        });
    }

    public static void SetMistakeStatus(this StudentDbEngine dbEngine,
        string mistakeId, bool pass, string comments,
        IDbConnection con = null)
    {
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, mistakeId);

        var input = new InputValues();
        input.Add(MistakeTable.ReadyToLib, pass);
        if (pass)
        {
            input.AddNull(MistakeTable.Comments);
        }
        else if (string.IsNullOrEmpty(comments))
        {
            input.Add(MistakeTable.Comments, "图片内容不正确");
        }
        else
        {
            input.Add(MistakeTable.Comments, comments);
        }

        dbEngine.Update(MistakeTable.TableName, input, where, con);
    }

    private static Dictionary<string, List<MistakeEntity>> AllStudentMistake(
        GetStudentDb getStudentDb,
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

    private static List<MistakeEntity> SelectMistake(this StudentDbEngine dbEngine,  
        WhereConditions where)
    {
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.Id);
        columns.AddSelect(MistakeTable.Subject);
        columns.AddSelect(MistakeTable.ReadyToLib);
        return dbEngine.Select<MistakeEntity>(where, null, columns);
    }
}