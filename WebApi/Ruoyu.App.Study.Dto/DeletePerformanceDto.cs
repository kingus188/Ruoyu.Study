using System;

namespace Ruoyu.App.Study.Dto;

public class DeletePerformanceDto
{
    public string StudentId { get; set; }

    public DateTime Date { get; set; }

    public string QuestionId { get; set; }
}