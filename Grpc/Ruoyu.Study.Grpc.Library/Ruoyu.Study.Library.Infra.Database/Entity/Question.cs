using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = QuestionTable.TableName)]
public class Question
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

    [MapColumn(Name = QuestionTable.Subject)]
    public int Subject { get; set; }

    [MapColumn(Name = QuestionTable.Grade)]
    public int Grade { get; set; }
}
