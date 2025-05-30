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

    public string PartOfSpeech { get; set; }
}

public class VocabularyBookDto
{
    public string Id { get; set; }

    public string BookName { get; set; }

    public string Description { get; set; }

    public string Category { get; set; }

    public short? EducationLevel { get; set; }

    public short? Grade { get; set; }
}