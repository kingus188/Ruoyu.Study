using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;
using System;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database.Extension;

public static class PerformanceExt
{
    public static bool AddPerformance(this RuoyuStudyDbEngine engine,
        PerformanceEty entity)
    {
        engine.Insert(entity);
        return true;
    }

    public static List<PerformanceEty> GetPerformances(this RuoyuStudyDbEngine engine)
    {
        var orderBy = new OrderByCondition(PerformanceTable.Date);
        return engine.Select<PerformanceEty>(null, orderBy);
    }

    public static List<PerformanceEty> GetPerformances(this RuoyuStudyDbEngine engine,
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