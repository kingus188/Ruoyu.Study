using System;

namespace Ruoyu.App.Study.Dto;

public class AddQuestionDto
{
    public int Level { get; set; }

    public int Type { get; set; }

    public string Picture { get; set; }

    public string Content { get; set; }
}

public class QuestionDto : AddQuestionDto
{
    public string Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public string UserId { get; set; }

    public string StudentId { get; set; }

    public string MistakeId { get; set; }
}

public class QueryQuestionDto
{
    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}