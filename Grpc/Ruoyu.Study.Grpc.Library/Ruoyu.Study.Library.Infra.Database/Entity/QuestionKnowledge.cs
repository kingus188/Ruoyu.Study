using Qz.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;

namespace Ruoyu.Study.Library.Infra.Database.Entity;

[MapTable(Name = QuestionKnowledgeTable.TableName)]
public class QuestionKnowledge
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
