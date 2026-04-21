namespace QuantumZhou.Identity.Domain;

public class AdminAppOptions
{
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;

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
