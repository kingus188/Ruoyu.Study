using Qz.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Vocabulary.Infra.Database.Entity;

[MapTable(Name = VocabularyBookTable.TableName)]
public class VocabularyBookEntity
{
    [MapColumn(Name = VocabularyBookTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyBookTable.BookName)]
    public string BookName { get; set; }

    [MapColumn(Name = VocabularyBookTable.Description)]
    public string Description { get; set; }

    [MapColumn(Name = VocabularyBookTable.Publisher)]
    public string Publisher { get; set; }

    [MapColumn(Name = VocabularyBookTable.EducationLevel)]
    public string EducationLevel { get; set; }

    [MapColumn(Name = VocabularyBookTable.Grade)]
    public string Grade { get; set; }

    [MapColumn(Name = VocabularyBookTable.Category)]
    public string Category { get; set; }

    [MapColumn(Name = VocabularyBookTable.DisplayOrder)]
    public int DisplayOrder { get; set; }

    [MapColumn(Name = VocabularyBookTable.Status)]
    public bool Status { get; set; }

    [MapColumn(Name = VocabularyBookTable.IconUrl)]
    public string IconUrl { get; set; }

    [MapColumn(Name = VocabularyBookTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyBookTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}