using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = LibraryCategoryTable.TableName)]
public class LibraryCategory
{
    [MapColumn(Name = LibraryCategoryTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = LibraryCategoryTable.Name)]
    public string Name { get; set; }

    [MapColumn(Name = LibraryCategoryTable.Description)]
    public string Description { get; set; }

    [MapColumn(Name = LibraryCategoryTable.ParentId)]
    public string ParentId { get; set; }

    [MapColumn(Name = LibraryCategoryTable.DisplayOrder)]
    public int DisplayOrder { get; set; }

    [MapColumn(Name = LibraryCategoryTable.Status)]
    public bool Status { get; set; }

    [MapColumn(Name = LibraryCategoryTable.IconUrl)]
    public string IconUrl { get; set; }

    [MapColumn(Name = LibraryCategoryTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = LibraryCategoryTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}
