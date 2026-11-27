using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaQuestionEdit(int ExpectedVersion, Guid RequestKey, List<EmendaRegion>? Regions, string? Reason);
