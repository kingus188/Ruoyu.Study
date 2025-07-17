using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Study;

[MapTable(Name = VocabularyTable.TableName)]
public class VocabularyEntity
{
    [MapColumn(Name = VocabularyTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyTable.Word)]
    public string Word { get; set; }

    [MapColumn(Name = VocabularyTable.Phonetic)]
    public string Phonetic { get; set; }

    [MapColumn(Name = VocabularyTable.PartOfSpeech)]
    public int PartOfSpeech { get; set; }

    [MapColumn(Name = VocabularyTable.Meaning)]
    public string Meaning { get; set; }

    [MapColumn(Name = VocabularyTable.Example)]
    public string Example { get; set; }  // 可空

    [MapColumn(Name = VocabularyTable.MultiMeaning)]
    public bool MultiMeaning { get; set; }

    [MapColumn(Name = VocabularyTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyTable.UpdatedAt)]
    public DateTime? UpdatedAt { get; set; }  // 可空
}