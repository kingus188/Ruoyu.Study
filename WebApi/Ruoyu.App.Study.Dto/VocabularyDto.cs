namespace Ruoyu.App.Study.Dto;

public class VocabularyBookEntryDto
{
    public string BookId { get; set; }
    public string WordId { get; set; }
    public int Order { get; set; }
}

public class VocabularyDto
{
    public string Id { get; set; }

    public string Word { get; set; }

    public string Phonetic { get; set; }

    public int PartOfSpeech { get; set; }

    public string Meaning { get; set; }

    public string Example { get; set; }

    public bool MultiMeaning { get; set; }
}

public class VocabularyBookDto
{
    public string Id { get; set; }

    public string BookName { get; set; }

    public string Description { get; set; }

    public short? Category { get; set; }

    public short? EducationLevel { get; set; }

    public short? Grade { get; set; }
}