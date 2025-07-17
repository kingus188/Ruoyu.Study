using Qz.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Entity;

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