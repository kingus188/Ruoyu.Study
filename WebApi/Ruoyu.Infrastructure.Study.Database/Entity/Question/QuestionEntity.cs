using System;

namespace Ruoyu.Infrastructure.Study.Database.Entity.Question;

public class QuestionEntity
{
    public string Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public int Level { get; set; }

    public int Type { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public byte[] Picture { get; set; }

    public string Content { get; set; }
}