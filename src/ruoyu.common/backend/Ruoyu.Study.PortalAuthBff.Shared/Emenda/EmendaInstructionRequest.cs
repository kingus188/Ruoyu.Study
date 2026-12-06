namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public sealed record EmendaInstructionRequest(int ExpectedVersion, Guid RequestKey, string? Instruction);
