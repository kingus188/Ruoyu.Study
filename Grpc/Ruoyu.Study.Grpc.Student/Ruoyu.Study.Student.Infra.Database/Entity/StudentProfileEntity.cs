using Qz.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Infra.Database.Entity;

/// <summary>
/// 学生档案实体
/// </summary>
[MapTable(Name = StudentProfileTable.TableName)]
public class StudentProfileEntity
{
    [MapColumn(Name = StudentProfileTable.Id, PrimaryKey = true)]
    public string Id { get; set; } = string.Empty;

    [MapColumn(Name = StudentProfileTable.Name)]
    public string Name { get; set; } = string.Empty;

    [MapColumn(Name = StudentProfileTable.Grade)]
    public int Grade { get; set; }

    [MapColumn(Name = StudentProfileTable.CurrentScore)]
    public int CurrentScore { get; set; }

    [MapColumn(Name = StudentProfileTable.Level)]
    public int Level { get; set; }

    [MapColumn(Name = StudentProfileTable.CreatedAt)]
    public DateTime CreatedAt { get; set; }

    [MapColumn(Name = StudentProfileTable.UpdatedAt)]
    public DateTime UpdatedAt { get; set; }
}
