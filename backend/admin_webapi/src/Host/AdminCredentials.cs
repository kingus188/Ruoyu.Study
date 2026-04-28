namespace Admin.WebApi;

internal sealed class AdminCredentials(string appId, string appSecret)
{
    public string AppId { get; } = appId;
    public string AppSecret { get; } = appSecret;
}
