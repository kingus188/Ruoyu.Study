using Qz.Infra.Auth.UserDb;
using Qz.Infra.Database;
using Qz.Infra.Database.Table;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database.Tables;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Infrastructure.Study.Database;

public class RuoyuDbEngine : UserDbEngine
{
    public RuoyuDbEngine(DbExecutor executor, IEnumerable<TableDefine> tables = null)
        : base(executor, GetTables(tables))
    {
    }

    private static IEnumerable<TableDefine> GetTables(IEnumerable<TableDefine> tables)
    {
        var ret = RuoyuBasicTables.Get().ToList();

        if (tables != null)
        {
            ret.AddRange(tables);
        }

        ret.Add(new TableDefine(typeof(PerformanceTable)));
        return ret;
    }
}