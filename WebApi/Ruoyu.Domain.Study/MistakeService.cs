using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static partial class MistakeService
{
    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId) || self.ReadyToLib;
    }

    public static void Add(StudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            entity.PHash = PerceptualHash.Calculate(entity.Source);

            // 获取最近1000条数据的hash，进行比较，相似就认为图片相同不允许添加
            var columns = new ColumnParam();
            columns.AddSelect(MistakeTable.PHash);
            var orderBy = new OrderByCondition(MistakeTable.Date, true);
            var pageParam = new PageParam
            {
                PageNumber = 1,
                PageSize = 1000
            };
            var existHash = dbEngine.PageSelect(rec => rec[0].ToString(), 
                MistakeTable.TableName, null, orderBy, columns, pageParam, out _, out _, null, tran);

            if (existHash.Any(item => PerceptualHash.Match(entity.PHash, item)))
            {
                throw new InvalidOperationException("exist same image.");
            }

            dbEngine.Insert(entity, null, tran);
        });
    }

    public static bool Delete(StudentDbEngine dbEngine, 
        string mistakeId)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var where = WhereConditions.Create<MistakeEntity>(mistakeId, out var tableName);
            var entity = dbEngine.Select<MistakeEntity>(where, null, con).FirstOrDefault();
            if(entity == null)
            {
                return true;
            }
            if(entity.Archived())
            {
                // 已归档数据不允许删除
                return false;
            }

            dbEngine.Delete(tableName, where, con);
            return true;
        });
    }

    public static bool Update(StudentDbEngine dbEngine, 
        MistakeEntity updateEntity)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var where = WhereConditions.Create<MistakeEntity>(updateEntity.Id, out var tableName);
            var existMistake = dbEngine.Select<MistakeEntity>(where, null, con).FirstOrDefault();
            if (existMistake == null)
            {
                return true;
            }
            if (existMistake.Archived())
            {
                // 已归档数据不允许更新
                return false;
            }

            var input = new InputValues();
            if(updateEntity.Subject > 0) input.Add(MistakeTable.Subject, updateEntity.Subject);
            if(updateEntity.Grade > 0) input.Add(MistakeTable.Grade, updateEntity.Grade);
            if(updateEntity.Date > DateTime.MinValue) input.Add(MistakeTable.Date, updateEntity.Date);
            if(updateEntity.Source is { Length: > 0 }) input.Add(MistakeTable.Source, updateEntity.Source);

            if(input.Items.Count > 0)
            {
                input.AddNull(MistakeTable.Comments); // 更新字段后重置备注
                dbEngine.Update(tableName, input, where, con);
                return true;
            }
            return false;
        });
    }

    public static List<string> GetLibraryIdList(StudentDbEngine dbEngine, IDbTransaction tran, 
        int subject, int grade, int count)
    {
        if (count <= 0) count = 10;
        if (count > 50) count = 50;
        // 首先应该找完全没有做过的
        var libIdList = GetLibListByNeverRedoMistake(dbEngine, tran, subject, grade);
        // 其次应该找做过但是错误率都还比较高的  正确次数/重做次数
        if(libIdList.Count < count)
        {

        }
        // 较长时间没有重做并且重做次数小于5次的  取最近的重做时间  
        if (libIdList.Count < count)
        {

        }

        return libIdList;
    }

    public static List<string> GetLibraryIdByMistake(StudentDbEngine dbEngine, IDbTransaction tran,
        List<string> mistakes, out int subject, out int grade)
    {
        subject = 0;
        grade = 0;
        var dataList = new List<MistakeData>();
        foreach (var id in mistakes)
        {
            var where = new WhereConditions();
            where.Add(MistakeTable.Id, id);
            var columns = new ColumnParam();
            columns.AddSelect(MistakeTable.LibId);
            columns.AddSelect(MistakeTable.Subject);
            columns.AddSelect(MistakeTable.Grade);
            var data = dbEngine.Select(rec => new MistakeData
            {
                LibId = rec[MistakeTable.LibId].ToString(),
                Subject = int.TryParse(rec[MistakeTable.Subject].ToString(), out var sub) ? sub : 0,
                Grade = int.TryParse(rec[MistakeTable.Grade].ToString(), out var gra) ? gra : 0,
            }, MistakeTable.TableName, where, null, columns, null, tran).First();
            dataList.Add(data);
        }

        // 每道题都已经入库并且是同年级同学科
        if (dataList.Count <= 0
            || dataList.Count != mistakes.Count 
            || 1 != dataList.Select(p => p.Subject).Distinct().Count() 
            || 1 != dataList.Select(p => p.Grade).Distinct().Count())
        {
            return null;
        }
        subject = dataList[0].Subject;
        grade = dataList[0].Grade;
        if(subject < 1 || grade < 1)
        {
            return null;
        }

        return dataList.Select(p => p.LibId).ToList();
    }

    private static List<string> GetLibListByNeverRedoMistake(StudentDbEngine dbEngine, IDbTransaction tran, 
        int subject, int grade)
    {
        var join = new JoinConditions(MistakeTable.TableName, MistakeTable.LibId,
            TaskTable.TableName, TaskTable.LibraryId, JoinType.Left);
        var where = new WhereConditions();
        where.Add(MistakeTable.Subject, subject);
        where.Add(MistakeTable.Grade, grade);
        where.AddIsNotNull(MistakeTable.LibId);
        where.AddIsNull(TaskTable.TaskId);
        var orderBy = new OrderByCondition(MistakeTable.Date);
        var columns = new ColumnParam();
        columns.AddSelect(MistakeTable.LibId);
        return dbEngine.Select(rec => rec[0].ToString(), join, where, orderBy, columns, null, tran);
    }

    private class MistakeData
    {
        public string LibId { get; init; }
        public int Subject { get; init; }
        public int Grade { get; init; }
    }
}