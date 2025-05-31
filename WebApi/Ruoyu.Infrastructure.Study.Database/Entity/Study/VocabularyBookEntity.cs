using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Study;

[MapTable(Name = VocabularyBookTable.TableName)]
public class VocabularyBookEntity
{
    [MapColumn(Name = VocabularyBookTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = VocabularyBookTable.BookName)]
    public string BookName { get; set; }

    [MapColumn(Name = VocabularyBookTable.Description)]
    public string Description { get; set; }  // 可空

    [MapColumn(Name = VocabularyBookTable.Category)]
    public short? Category { get; set; }  // 可空

    [MapColumn(Name = VocabularyBookTable.EducationLevel)]
    public short? EducationLevel { get; set; }  // 可空

    [MapColumn(Name = VocabularyBookTable.Grade)]
    public short? Grade { get; set; }  // 可空

    [MapColumn(Name = VocabularyBookTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = VocabularyBookTable.UpdatedAt)]
    public DateTime? UpdatedAt { get; set; }  // 可空
}