namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>The mistake-http-v11 <c>sourceKind</c> values and the reads Portal derives from them.</summary>
public static class MistakeSourceKind
{
    public const string Extraction = "extraction";
    public const string Legacy = "legacy";

    /// <summary>The display role of <see cref="MistakeContentImageDto.Role"/> (mistake-http-v11 has no other role).</summary>
    public const string QuestionRole = "question";

    /// <summary>Extraction pictures are read through Emenda's caller-scoped per-mistake image route.</summary>
    public static bool IsManaged(MistakeItemDto item) => item.SourceKind == Extraction;
}
