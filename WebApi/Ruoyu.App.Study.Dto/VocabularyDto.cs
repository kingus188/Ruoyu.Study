namespace Ruoyu.App.Study.Dto;

public class ReviewVocabularyRequest
{
    public string BookId { get; set; }

    public string WordId { get; set; }

    public bool IsCorrect { get; set; }
}