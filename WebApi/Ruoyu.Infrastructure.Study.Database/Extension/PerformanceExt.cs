using Qz.Infra.Database.Condition;
using Ruoyu.Infrastructure.Study.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;
using Ruoyu.Infrastructure.Study.Model;
using System;
using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Database.Extension;

public static class PerformanceExt
{
    public static bool DeletePerformance(this RuoyuStudentDbEngine engine,
        string id)
    {
        var where = new WhereConditions();
        where.Add(PerformanceTable.Id, id);
        engine.Delete(PerformanceTable.TableName, where);
        return true;
    }

    public static List<PerformanceEty> GetPerformances(this RuoyuStudentDbEngine engine,
        DateTime begin, DateTime end, EnumSubject subject)
    {
        var where = new WhereConditions();
        where.Add(PerformanceTable.Date, begin, WhereOperator.GreaterEqual);
        where.Add(PerformanceTable.Date, end, WhereOperator.LessEqual);
        if (subject != EnumSubject.None)
        {
            where.Add(PerformanceTable.Subject, (int)subject);
        }
        return engine.Select<PerformanceEty>(where, null);
    }
}