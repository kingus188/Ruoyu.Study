using System;
using System.Collections.Generic;

namespace Ruoyu.App.Study.Dto;

public class TaskInfoDto
{
    public string TaskId { get; set; }

    public int Subject { get; set; }

    public int Grade { get; set; }

    public DateTime AssignedDate { get; set; }

    public int ItemCount { get; set; }

    public bool NeedsGrading { get; set; }
}

public class TaskFullInfoDto : TaskInfoDto
{
    public List<TaskItemDto> Items { get; set; }
}

public class TaskItemDto : TaskCommitDto
{
    public string LibraryId { get; set; }

    public string Comments { get; set; }

    public DateTime? SubmissionDate { get; set; }

    public bool IsCorrect { get; set; }

    public DateTime? GradingDate { get; set; }

    public string Feedback { get; set; }

    public string GradingImage { get; set; }
}

public class TaskCommitDto
{
    public long ItemId { get; set; }

    public string TaskId { get; set; }

    public string ResultImg { get; set; }

    public string ResultTxt { get; set; }
}

public class TaskGradingDto
{
    public long ItemId { get; set; }

    public string TaskId { get; set; }

    public bool IsCorrect { get; set; }

    public string Comments { get; set; }

    public string GradingImageData { get; set; }
}

public class TaskQueryImageDto
{
    public string Id { get; set; }

    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

public class TaskUploadCacheInfoDto
{
    public string Id { get; set; }

    public string TaskItemId { get; set; }
}

public class TaskUploadCacheDto : TaskUploadCacheInfoDto
{
    public string Image { get; set; }
}

public class NewTaskDto
{
    public int Subject { get; set; }

    public List<string> Questions { get; set; }
}