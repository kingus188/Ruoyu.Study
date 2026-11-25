namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

/// <summary>
/// The Emenda display-size vocabulary (mistake-http-v6 / emenda-extraction-v2). Lists and cards use
/// variants; viewers and the box editor use full. Unknown names are refused before any upstream call.
/// </summary>
public static class EmendaImageSize
{
    public const string Full = "full";
    public const int VariantLimit = 4 * 1024 * 1024;

    /// <summary>null/empty/full/large/original mean full; medium/small/thumbnail are variants; otherwise null.</summary>
    public static string? Normalize(string? size)
    {
        if (string.IsNullOrWhiteSpace(size)) return Full;
        return size.Trim().ToLowerInvariant() switch
        {
            "full" or "large" or "original" => Full,
            "medium" => "medium",
            "small" => "small",
            "thumbnail" => "thumbnail",
            _ => null
        };
    }
}
