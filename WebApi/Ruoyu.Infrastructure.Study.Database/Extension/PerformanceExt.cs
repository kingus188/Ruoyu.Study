using Qz.Infra.Auth.UserDb;
using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Database.Extension;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;
using System;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database.Extension;


public static class PerformanceExt
{
    public static bool AddPerformance(this UserDbEngine engine,
        PerformanceEty entity)
    {
        return engine.Executor.Execute(conn =>
        {
            if (engine.ExistStuId(conn, entity.StudentId))
            {
                engine.Insert(entity, conn);
                return true;
            }

            return false;
        });
    }

    public static List<PerformanceEty> GetPerformances(this UserDbEngine engine,
        string stuId)
    {
        var orderBy = new OrderByCondition(PerformanceTable.Date);
        var where = new WhereConditions();
        where.Add(PerformanceTable.StudentId, stuId);
        return engine.Select<PerformanceEty>(where, orderBy);
    }

    public static List<PerformanceEty> GetPerformances(this UserDbEngine engine,
        DateTime begin, DateTime end)
    {
        var where = new WhereConditions();
        where.Add(PerformanceTable.Date, begin, WhereOperator.GreaterEqual);
        where.Add(PerformanceTable.Date, end, WhereOperator.LessEqual);
        return engine.Select<PerformanceEty>(where, null);
    }

    //public static bool DeletePerformance(this UserDbEngine engine,
    //    string stuId, DateTime date, string questionId)
    //{
    //    var where = new 
    //}
}