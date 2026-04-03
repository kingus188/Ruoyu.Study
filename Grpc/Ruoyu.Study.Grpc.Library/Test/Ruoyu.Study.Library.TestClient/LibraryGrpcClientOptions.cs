namespace Ruoyu.Study.Library.TestClient;

internal static class LibraryGrpcClientOptions
{
    public const string SectionName = "GrpcClient";
}

internal class LibraryGrpcClientConfig
{
    public bool IgnoreCerts { get; set; } = true;
    public bool UseHttp2UnencryptedSupport { get; set; } = false;
    public List<GrpcServiceConfig> Services { get; set; } = [];
}

internal class GrpcServiceConfig
{
    public string Name { get; set; } = string.Empty;
    public string ServiceUrl { get; set; } = string.Empty;
}
