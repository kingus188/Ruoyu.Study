using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = KnowledgeTable.TableName)]
public class Knowledge
{
    [MapColumn(Name = KnowledgeTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = KnowledgeTable.ParentId)]
    public string ParentId { get; set; }

    [MapColumn(Name = KnowledgeTable.Name)]
    public string Name { get; set; }

    [MapColumn(Name = KnowledgeTable.Description)]
    public string Description { get; set; }

    [MapColumn(Name = KnowledgeTable.CreatedBy)]
    public string CreatedBy { get; set; }

    [MapColumn(Name = KnowledgeTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = KnowledgeTable.IsReferenced)]
    public bool IsReferenced { get; set; }

    [MapColumn(Name = KnowledgeTable.Subject)]
    public int? Subject { get; set; }

    [MapColumn(Name = KnowledgeTable.Grade)]
    public int? Grade { get; set; }

    [MapColumn(Name = KnowledgeTable.UpdatedBy)]
    public string UpdatedBy { get; set; }

    [MapColumn(Name = KnowledgeTable.UpdatedAt)]
    public DateTime? UpdatedAt { get; set; }
}
