using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaRegionAnalysisRequest(int ExpectedVersion, EmendaRegion Region, Guid? QuestionId,
    int Width, int Height, string Preview);
