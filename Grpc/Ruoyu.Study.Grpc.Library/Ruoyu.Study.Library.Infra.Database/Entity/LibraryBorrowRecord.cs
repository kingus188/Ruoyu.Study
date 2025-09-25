using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = LibraryBorrowRecordTable.TableName)]
public class LibraryBorrowRecord
{
    [MapColumn(Name = LibraryBorrowRecordTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.BookId)]
    public string BookId { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.UserId)]
    public string UserId { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.BorrowDate)]
    public DateTime BorrowDate { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.DueDate)]
    public DateTime DueDate { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.ReturnDate)]
    public DateTime? ReturnDate { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.Status)]
    public string Status { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.Notes)]
    public string Notes { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = LibraryBorrowRecordTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}
