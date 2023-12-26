using System;

namespace Ruoyu.App.Study.Dto;

public class PerformanceDto
{
    public string StudentId { get; set; }

    public DateTime Date { get; set; }

    public string QuestionId { get; set; }

    public byte[] Answer { get; set; }

    public bool Correct { get; set; }
}