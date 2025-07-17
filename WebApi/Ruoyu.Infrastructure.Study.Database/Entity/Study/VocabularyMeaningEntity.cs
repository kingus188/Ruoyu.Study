using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Study;

[MapTable(Name = VocabularyMeaningTable.TableName)]
public class VocabularyMeaningEntity
{
    [MapColumn(Name = VocabularyMeaningTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.VocabularyId)]
    public string VocabularyId { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.PartOfSpeech)]
    public int PartOfSpeech { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.Meaning)]
    public string Meaning { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.Example)]
    public string Example { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyMeaningTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}