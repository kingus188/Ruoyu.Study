using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;
using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Question;

[MapTable(Name = QuestionTable.TableName)]
public class QuestionEntity
{
    [MapColumn(Name = QuestionTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = QuestionTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = QuestionTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }

    [MapColumn(Name = QuestionTable.Level)]
    public int Level { get; set; }

    [MapColumn(Name = QuestionTable.Type)]
    public int Type { get; set; }

    [MapColumn(Name = QuestionTable.Width)]
    public int Width { get; set; }

    [MapColumn(Name = QuestionTable.Height)]
    public int Height { get; set; }

    [MapColumn(Name = QuestionTable.Picture)]
    public byte[] Picture { get; set; }

    [MapColumn(Name = QuestionTable.Content)]
    public string Content { get; set; }

    [MapColumn(Name = QuestionTable.UserId)]
    public string UserId { get; set; }

    [MapColumn(Name = QuestionTable.StudentId)]
    public string StudentId { get; set; }

    [MapColumn(Name = QuestionTable.MistakeId)]
    public string MistakeId { get; set; }
}