namespace Ruoyu.App.Study.Dto;

public class AddKnowledgeDto
{
    public string ParentId { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public int? Subject { get; set; }

    public int? Grade { get; set; }
}

public class KnowledgeDto : AddKnowledgeDto
{
    public string Id { get; set; }
}

public class KnowledgeTagDto
{
    public string KnowledgeId { get; set; }
    public double Weight { get; set; }
}