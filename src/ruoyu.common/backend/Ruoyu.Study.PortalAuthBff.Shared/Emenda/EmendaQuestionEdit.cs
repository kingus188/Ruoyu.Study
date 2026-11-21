using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaQuestionEdit(int ExpectedVersion, Guid RequestKey, List<EmendaRegion>? Regions,
    string? QuestionNumber, int Subject, string? Statement, string? StudentAnswer, string? ReferenceAnswer, string? Evidence, string? Reason);
