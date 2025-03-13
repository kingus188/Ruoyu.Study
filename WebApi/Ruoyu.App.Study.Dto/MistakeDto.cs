using System;

namespace Ruoyu.App.Study.Dto;

public class AddMistakeDto
{
    public int SubjectId { get; set; }

    public int Grade { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}

public class MistakeDto : AddMistakeDto
{
    public string Id { get; set; }

    public string Comments { get; set; }

    public bool Archived { get; set; }
}

public class QueryMistakeDto
{
    public int SubjectId { get; set; }

    public DateTime Before { get; set; }

    public bool Archived { get; set; }

    public int TackCount { get; set; } = 5;
}

public class SetSyncFlagDto
{
    public string ReviewId { get; set; }

    public bool Pass { get; set; }

    public string Comments { get; set; }
}

public class CreateRedoMistakeTaskDto
{
    public int SubjectId { get; set; }

    public int Grade { get; set; }

    public int TackCount { get; set; } = 10;
}

public class MistakeProcessLogDto
{
    public string Id { get; set; }

    public string MistakeId { get; set; }

    public DateTime Date { get; set; }

    public string Image { get; set; }

    public int Action { get; set; }

    public bool Pass { get; set; }

    public string Comments { get; set; }
}

public class MistakeImgLogDto
{
    public string MistakeId { get; set; }

    public string ProcessLogId { get; set; }
}

public class MistakeImgUploadDto
{
    public string MistakeId { get; set; }

    public string ImageData { get; set; }
}