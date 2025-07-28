using Qz.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Entity;

[MapTable(Name = VocabularyTable.TableName)]
public class Vocabulary
{
    [MapColumn(Name = VocabularyTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyTable.Word)]
    public string Word { get; set; }

    [MapColumn(Name = VocabularyTable.Phonetic)]
    public string Phonetic { get; set; }

    [MapColumn(Name = VocabularyTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}