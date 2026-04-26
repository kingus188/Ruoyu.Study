using System.Text.Json;

namespace QuantumZhou.Identity.Domain;

public class AdminAppOptions
{
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;

    public static AdminAppOptions LoadFromEnvironmentOrGenerate(bool forceGenerate = false)
    {
        // Check for environment variables first (for CI/automated testing)
        var envAppId = Environment.GetEnvironmentVariable("ADMIN_APP_ID");
        var envAppSecret = Environment.GetEnvironmentVariable("ADMIN_APP_SECRET");

        if (!string.IsNullOrEmpty(envAppId) && !string.IsNullOrEmpty(envAppSecret) && !forceGenerate)
        {
            return new AdminAppOptions
            {
                AppId = envAppId!,
                AppSecret = envAppSecret!
            };
        }

        // Generate new credentials
        var credentialsGenerator = new AdminCredentialsGenerator();
        var credentialInfo = credentialsGenerator.GenerateCredentials();

        return new AdminAppOptions
        {
            AppId = credentialInfo.AppId,
            AppSecret = credentialInfo.AppSecret
        };
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(AppId))
        {
            throw new InvalidOperationException("AdminApp:AppId configuration is missing or empty");
        }
        if (string.IsNullOrWhiteSpace(AppSecret))
        {
            throw new InvalidOperationException("AdminApp:AppSecret configuration is missing or empty");
        }
    }
}
