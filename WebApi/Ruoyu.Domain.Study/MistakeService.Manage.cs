using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.App.Study.Dto;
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
    /// 获取单个学生的所有未同步到题库的错题记录
    /// </summary>
    /// <param name="dbEngine"></param>
    /// <returns></returns>
    public static List<MistakeEntity> GetAllUnarchivedMistake(RuoyuStudentDbEngine dbEngine)
    {
        var where = new WhereConditions();
        where.AddIsNull(MistakeTable.LibId);
        where.AddIsNull(MistakeTable.Comments);
        where.Add(MistakeTable.ReadyToLib, false);
        return dbEngine.Select<MistakeEntity>(where, null);
    }

    /// <summary>
    /// 添加审核错题任务到主库
    /// </summary>
    /// <param name="dbEngine"></param>
    /// <param name="tran"></param>
    /// <param name="entity"></param>
    public static void AddReviewMistakeEntity(RuoyuStudyDbEngine dbEngine, IDbTransaction tran,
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

    public static void SetReviewResult(RuoyuStudyDbEngine mainDb, RuoyuStudentDbEngine stuDb, 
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

    private static void SetMistakeStatus(RuoyuStudentDbEngine stuDb, SetSyncFlagDto request, ReviewMistakeEntity reviewTask)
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