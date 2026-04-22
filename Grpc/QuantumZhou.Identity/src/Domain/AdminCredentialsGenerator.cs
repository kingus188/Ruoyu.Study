using System.Text.Json;

namespace QuantumZhou.Identity.Domain;

public class CredentialInfo
{
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
}

public class AdminCredentialsGenerator
{
    private readonly string _credentialsDirectory;
    private readonly string _credentialsFilePath;
    
    public AdminCredentialsGenerator()
    {
        _credentialsDirectory = Path.Combine(AppContext.BaseDirectory, "admin-credentials");
        _credentialsFilePath = Path.Combine(_credentialsDirectory, "credentials.json");
        
        // Ensure directory exists
        if (!Directory.Exists(_credentialsDirectory))
        {
            Directory.CreateDirectory(_credentialsDirectory);
        }
    }

    public CredentialInfo GenerateCredentials()
    {
        var appId = Guid.NewGuid().ToString("N"); // UUID without hyphens
        var appSecretBytes = new byte[32]; // 32 bytes = 256 bits
        using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
        {
            rng.GetBytes(appSecretBytes);
        }
        var appSecret = Convert.ToBase64String(appSecretBytes);
        
        var credentialInfo = new CredentialInfo
        {
            AppId = appId,
            AppSecret = appSecret,
            GeneratedAt = DateTime.UtcNow
        };
        
        // Write to file
        var jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        var json = JsonSerializer.Serialize(credentialInfo, jsonOptions);
        File.WriteAllText(_credentialsFilePath, json);
        
        return credentialInfo;
    }

    public CredentialInfo? ReadCredentials()
    {
        if (!File.Exists(_credentialsFilePath))
        {
            return null;
        }
        
        try
        {
            var json = File.ReadAllText(_credentialsFilePath);
            return JsonSerializer.Deserialize<CredentialInfo>(json);
        }
        catch
        {
            return null;
        }
    }
}