using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity;

[MapTable(Name = PerformanceTable.TableName)]
public class PerformanceEty
{
    [MapColumn(Name = PerformanceTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = PerformanceTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = PerformanceTable.Date)]
    public DateTime Date { get; set; }

    [MapColumn(Name = PerformanceTable.Answer)]
    public byte[] Answer { get; set; }

    [MapColumn(Name = PerformanceTable.Correct)]
    public bool Correct { get; set; }

    [MapColumn(Name = PerformanceTable.QuestionId)]
    public string QuestionId { get; set; }
}