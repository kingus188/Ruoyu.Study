using Qz.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Entity;

[MapTable(Name = VocabularyMeaningTable.TableName)]
public class VocabularyMeaning
{
    [MapColumn(Name = VocabularyMeaningTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.VocabularyId)]
    public string VocabularyId { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.BookId)]
    public string BookId { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.PartOfSpeech)]
    public string PartOfSpeech { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.Meaning)]
    public string Meaning { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.Example)]
    public string Example { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}