using System;

namespace Ruoyu.App.Study.Dto;

public class TaskDto
{
    public string TaskId { get; set; }

    public int Subject { get; set; }

    public int Grade { get; set; }

    public DateTime AssignedDate { get; set; }

    public int ItemCount { get; set; }
}