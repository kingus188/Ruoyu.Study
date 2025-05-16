using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;

namespace Ruoyu.Domain.Study;

public static partial class MistakeService
{
    public static void Add(StudentDbEngine dbEngine, 
        MistakeEntity entity)
    {
        dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = dbEngine.GenerateUtcTimeId(MistakeTable.TableName, MistakeTable.Id, null, tran);
            entity.Date = DateTime.UtcNow;
            entity.Hash = GetHash(entity.Source);

            // 获取最近1000条数据的hash，进行比较，相似就认为图片相同不允许添加
            var columns = new ColumnParam();
            columns.AddSelect(MistakeTable.Hash);
            var orderBy = new OrderByCondition(MistakeTable.Date, true);
            var pageParam = new PageParam
            {
                PageNumber = 1,
                PageSize = 1000
            };
            var existHash = dbEngine.PageSelect(rec => rec[0].ToString(), 
                MistakeTable.TableName, null, orderBy, columns, pageParam, out _, out _, null, tran);

            if (existHash.Any(item => entity.Hash == item))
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
            if (existMistake == null || existMistake.Archived())
            {
                if (updateEntity.Subject > 0
                || updateEntity.Grade > 0
                || updateEntity.Source is { Length: > 0 })
                {
                    // 已归档数据不允许更新这些字段
                    return false;
                }
            }

            var input = new InputValues();
            if(updateEntity.Subject > 0) input.Add(MistakeTable.Subject, updateEntity.Subject);
            if(updateEntity.Grade > 0) input.Add(MistakeTable.Grade, updateEntity.Grade);
            if(updateEntity.Source is { Length: > 0 }) input.Add(MistakeTable.Source, updateEntity.Source);
            if(!string.IsNullOrEmpty(updateEntity.Comments)) input.Add(MistakeTable.Comments, updateEntity.Comments);

            if(input.Items.Count > 0)
            {
                if (updateEntity.Date > DateTime.MinValue)
                {
                    input.Add(MistakeTable.Date, updateEntity.Date);
                }
                else
                {
                    input.Add(MistakeTable.Date, DateTime.UtcNow);
                }
                
                dbEngine.Update(tableName, input, where, con);
                return true;
            }
            return false;
        });
    }

    public static void UpdateLibraryId(StudentDbEngine dbEngine, string mistakeId, string libraryId, 
        IDbConnection con = null, IDbTransaction tran = null)
    {
        var input = new InputValues();
        input.Add(MistakeTable.LibId, libraryId);
        var where = new WhereConditions();
        where.Add(MistakeTable.Id, mistakeId);
        dbEngine.Update(MistakeTable.TableName, input, where, con, tran);
    }

    public static bool Archived(this MistakeEntity self)
    {
        return !string.IsNullOrEmpty(self.LibraryId);
    }

    private static string GetHash(byte[] data)
    {
        using var sha256 = SHA256.Create();
        var hashBytes = sha256.ComputeHash(data);
        var hashString = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        return hashString;
    }
}