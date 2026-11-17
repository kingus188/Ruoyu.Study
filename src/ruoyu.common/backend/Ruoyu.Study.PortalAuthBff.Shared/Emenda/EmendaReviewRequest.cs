namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaReviewRequest(int ReviewStatus, string? RootCause, string? ReturnReason);
