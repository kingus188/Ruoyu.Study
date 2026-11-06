namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// A motivational line in the student sign-in page's rotation pool (ADR-0030 consequences). Only
/// enabled lines are shown; one is picked at random each time the page opens.
/// </summary>
public sealed record LoginQuote(Guid Id, string Text, bool Enabled, string Source, DateTimeOffset CreatedAt)
{
    /// <summary>Longest line the sign-in page shows well (two short lines of the landing title).</summary>
    public const int MaxLength = 40;

    public const string SourceAi = "ai";
    public const string SourceManual = "manual";

    /// <summary>The line as stored: trimmed, inner whitespace collapsed; null when it cannot be a line.</summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length is >= 2 and <= MaxLength ? collapsed : null;
    }
}
