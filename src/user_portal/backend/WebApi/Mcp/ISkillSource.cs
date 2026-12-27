namespace WebApi.Mcp;

internal interface ISkillSource
{
    IReadOnlyList<SkillPackage.Policy> Releases { get; }
    Task<SkillPackage> LoadAsync(ProviderAccess access, SkillPackage.Policy release, CancellationToken ct);
}
