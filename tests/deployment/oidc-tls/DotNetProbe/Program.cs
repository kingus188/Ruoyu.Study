namespace Ruoyu.Study.Deployment.TlsProbe;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Platform chain, SAN and lifetime validation remain enabled. Trust is process owned.
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        try
        {
            using var response = await client.GetAsync(args[0]);
            if (!response.IsSuccessStatusCode) return 2;
            Console.WriteLine("PASS: DOTNET_TLS"); return 0;
        }
        catch (HttpRequestException) { Console.WriteLine("FAIL: DOTNET_TLS"); return 1; }
    }
}
