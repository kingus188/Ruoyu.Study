using Qz.Infra.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Question;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Question;

[MapTable(Name = QuestionKnowledgeTable.TableName)]
public class QuestionKnowledgeEntity
{
    [MapColumn(Name = QuestionKnowledgeTable.Id, PrimaryKey = true)]
    public string Id { get; set; }

    [MapColumn(Name = QuestionKnowledgeTable.QuestionId)]
    public string QuestionId { get; set; }

    [MapColumn(Name = QuestionKnowledgeTable.KnowledgeId)]
    public string KnowledgeId { get; set; }

    [MapColumn(Name = QuestionKnowledgeTable.Weight)]
    public double Weight { get; set; }
}