namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>The mistake-http-v9 <c>sourceKind</c> values and the reads Portal derives from them.</summary>
public static class MistakeSourceKind
{
    public const string Extraction = "extraction";
    public const string Conversation = "conversation";
    public const string Legacy = "legacy";

    /// <summary>The display role of <see cref="MistakeContentImageDto.Role"/>; the other role is an original kept as evidence.</summary>
    public const string QuestionRole = "question";

    public static bool IsConversation(MistakeItemDto item) => item.SourceKind == Conversation;

    /// <summary>Extraction and conversation pictures are read through Emenda's caller-scoped per-mistake image route.</summary>
    public static bool IsManaged(MistakeItemDto item) => item.SourceKind is Extraction or Conversation;
}
