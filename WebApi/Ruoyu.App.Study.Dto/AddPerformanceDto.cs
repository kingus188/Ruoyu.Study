using System;

namespace Ruoyu.App.Study.Dto;

public class AddPerformanceDto
{
    public string StudentId { get; set; }

    public int Subject { get; set; }

    public DateTime Date { get; set; }

    public byte[] Answer { get; set; }

    public bool Correct { get; set; }

    public string QuestionId { get; set; }
}