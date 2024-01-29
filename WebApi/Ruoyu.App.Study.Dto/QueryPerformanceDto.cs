using System;

namespace Ruoyu.App.Study.Dto;

public class QueryPerformanceDto
{
    public string StudentId { get; set; }

    public DateTime Begin { get; set; }

    public DateTime End { get; set; }

    public int Subject { get; set; }
}