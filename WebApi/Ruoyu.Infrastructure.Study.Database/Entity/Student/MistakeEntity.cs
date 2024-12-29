using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Student;

[MapTable(Name = MistakeTable.TableName)]
public class MistakeEntity
{
    [MapColumn(Name = MistakeTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = MistakeTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = MistakeTable.Grade)]
    public int Grade { get; set; }

    [MapColumn(Name = MistakeTable.Date)]
    public DateTime Date { get; set; }

    [MapColumn(Name = MistakeTable.Source)]
    public byte[] Source { get; set; }

    [MapColumn(Name = MistakeTable.ReadyToLib)]
    public bool ReadyToLib { get; set; } // TODO: REMOVE

    [MapColumn(Name = MistakeTable.Hash)]
    public string Hash { get; set; }

    [MapColumn(Name = MistakeTable.LibId)]
    public string LibraryId { get; set; }

    [MapColumn(Name = MistakeTable.Comments)]
    public string Comments { get; set; }

    [MapColumn(Name = MistakeTable.Deleted)]
    public bool Deleted { get; set; }
}