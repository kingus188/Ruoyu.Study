using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Study;

[MapTable(Name = ReviewMistakeTable.TableName)]
public class ReviewMistakeEntity
{
    [MapColumn(Name = ReviewMistakeTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = ReviewMistakeTable.StudentId)]
    public string StudentId { get; set; }

    [MapColumn(Name = ReviewMistakeTable.MistakeId)]
    public string MistakeId { get; set; }

    [MapColumn(Name = ReviewMistakeTable.Subject)]
    public int Subject { get; set; }
}