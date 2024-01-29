using System;

namespace Ruoyu.App.Study.Dto;

public class PerformanceDto
{
    public string Id { get; set; }

    public int Subject { get; set; }

    public DateTime Date { get; set; }

    public byte[] Answer { get; set; }

    public bool Correct { get; set; }

    public string QuestionId { get; set; }
}