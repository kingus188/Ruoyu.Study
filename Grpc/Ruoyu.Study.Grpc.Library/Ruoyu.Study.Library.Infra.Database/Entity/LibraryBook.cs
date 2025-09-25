using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = LibraryBookTable.TableName)]
public class LibraryBook
{
    [MapColumn(Name = LibraryBookTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = LibraryBookTable.Title)]
    public string Title { get; set; }

    [MapColumn(Name = LibraryBookTable.Author)]
    public string Author { get; set; }

    [MapColumn(Name = LibraryBookTable.Isbn)]
    public string Isbn { get; set; }

    [MapColumn(Name = LibraryBookTable.Publisher)]
    public string Publisher { get; set; }

    [MapColumn(Name = LibraryBookTable.PublishDate)]
    public string PublishDate { get; set; }

    [MapColumn(Name = LibraryBookTable.Description)]
    public string Description { get; set; }

    [MapColumn(Name = LibraryBookTable.CategoryId)]
    public string CategoryId { get; set; }

    [MapColumn(Name = LibraryBookTable.CoverUrl)]
    public string CoverUrl { get; set; }

    [MapColumn(Name = LibraryBookTable.PageCount)]
    public int PageCount { get; set; }

    [MapColumn(Name = LibraryBookTable.Language)]
    public string Language { get; set; }

    [MapColumn(Name = LibraryBookTable.Status)]
    public string Status { get; set; }

    [MapColumn(Name = LibraryBookTable.Location)]
    public string Location { get; set; }

    [MapColumn(Name = LibraryBookTable.DisplayOrder)]
    public int DisplayOrder { get; set; }

    [MapColumn(Name = LibraryBookTable.IsActive)]
    public bool IsActive { get; set; }

    [MapColumn(Name = LibraryBookTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = LibraryBookTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}
