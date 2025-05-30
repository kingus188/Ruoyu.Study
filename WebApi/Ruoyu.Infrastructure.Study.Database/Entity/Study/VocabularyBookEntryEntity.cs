using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Study;

[MapTable(Name = VocabularyBookEntryTable.TableName)]
public class VocabularyBookEntryEntity
{
    [MapColumn(Name = VocabularyBookEntryTable.BookId)]
    public string BookId { get; set; }

    [MapColumn(Name = VocabularyBookEntryTable.WordId)]
    public string WordId { get; set; }

    [MapColumn(Name = VocabularyBookEntryTable.SortOrder)]
    public int SortOrder { get; set; }

    [MapColumn(Name = VocabularyBookEntryTable.AddedAt)]
    public DateTime AddedAt { get; set; }
}