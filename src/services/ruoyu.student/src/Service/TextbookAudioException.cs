namespace Ruoyu.Study.Student.Service;

public sealed class TextbookAudioException(int status, int? retryAfter = null) : Exception("Textbook audio request failed.")
{
    public int Status { get; } = status;
    public int? RetryAfter { get; } = retryAfter;
    public string Code => Status switch
    {
        400 => "TEXTBOOK_AUDIO_INVALID_REQUEST",
        404 => "TEXTBOOK_AUDIO_NOT_FOUND",
        422 => "TEXTBOOK_AUDIO_BOOK_DISABLED",
        429 => "TEXTBOOK_AUDIO_RATE_LIMITED",
        _ => "TEXTBOOK_AUDIO_UNAVAILABLE"
    };
}
