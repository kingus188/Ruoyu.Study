using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;
using System;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database.Extension;

public static class PerformanceExt
{
    public static bool DeletePerformance(this RuoyuStudyDbEngine engine,
        DateTime date, string questionId)
    {
        var where = new WhereConditions();
        where.Add(PerformanceTable.Date, date);
        where.Add(PerformanceTable.QuestionId, questionId);
        engine.Delete(PerformanceTable.TableName, where);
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
}