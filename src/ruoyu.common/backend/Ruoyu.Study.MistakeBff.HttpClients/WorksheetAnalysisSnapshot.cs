namespace Ruoyu.Study.MistakeBff.HttpClients;

public sealed record WorksheetAnalysisSnapshot(
    string? Statement,
    string? StudentAnswer,
    string? ReferenceAnswer,
    string? Explanation,
    string? Evidence,
    int? SourceVersion);
