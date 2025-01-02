using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = MistakeProcessLogTable.TableName)]
public class MistakeProcessLogEntity
{
    [MapColumn(Name = MistakeProcessLogTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.MistakeId)]
    public string MistakeId { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.Date)]
    public DateTime Date { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.Image)]
    public byte[] Image { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.Action)]
    public int Action { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.Pass)]
    public bool Pass { get; set; }

    [MapColumn(Name = MistakeProcessLogTable.Comments)]
    public string Comments { get; set; }
}