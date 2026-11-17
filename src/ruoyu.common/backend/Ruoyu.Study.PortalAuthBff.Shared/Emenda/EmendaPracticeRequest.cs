namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaPracticeRequest(string? StudentAnswer, bool? IsCorrect, string? Comments);
