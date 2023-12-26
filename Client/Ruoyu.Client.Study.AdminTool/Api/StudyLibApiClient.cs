using System.Net.Http.Headers;

namespace Ruoyu.Client.Study.AdminTool.Api;

internal class StudyLibApiClient
{
    private readonly HttpClient _httpClient;

    #region Singleton

    private StudyLibApiClient()
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false
        };

        var client = new HttpClient(handler);
        client.BaseAddress = new Uri("http://192.168.55.2:8765");
        client.Timeout = new TimeSpan(0, 0, 0, 60, 0);
        client.DefaultRequestHeaders.Accept.Clear();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _httpClient = client;
    }

    public static StudyLibApiClient Instance { get; } = new();

    #endregion
}