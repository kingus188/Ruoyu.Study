using Emenda.HttpContracts;

namespace Ruoyu.Study.MistakeBff.HttpClients;

public sealed record ConversationReview(IReadOnlyList<ReviewAttempt> Attempts, string? Analysis)
{
    public static ConversationReview? From(MistakeItemDto item)
    {
        if (!MistakeSourceKind.IsConversation(item) || item.ConversationSource is not { } snapshot) return null;
        var attempts = snapshot.Attempts.Select(a => new ReviewAttempt(a.Attempt.Quote, a.Outcome, a.Evidence, a.RetractsMistake)).ToArray();
        var saved = snapshot.Analysis;
        var hash = snapshot.EvidenceHash(item.Subject, (int)item.ReviewStatus, item.RootCause,
            item.SourceRegions.Select(r => new ConversationEvidenceRegion(r.SourceImagePath,
                r.BoundingBox is { } box ? [box.X1, box.Y1, box.X2, box.Y2] : null)));
        return new(attempts, saved is { Version: 1 } && saved.EvidenceHash == hash ? saved.Content : null);
    }
}

public sealed record ReviewAttempt(string Answer, string Outcome, string Evidence, bool Retracted);
