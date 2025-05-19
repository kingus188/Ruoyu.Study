using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = PracticeStatsTable.TableName)]
public class PracticeStatsEntity
{
    [MapColumn(Name = PracticeStatsTable.LibraryId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = PracticeStatsTable.TotalAttempts)]
    public int TotalAttempts { get; set; }

    [MapColumn(Name = PracticeStatsTable.TotalCorrect)]
    public int TotalCorrect { get; set; }

    [MapColumn(Name = PracticeStatsTable.LastUpdate)]
    public DateTime LastUpdate { get; set; }
}