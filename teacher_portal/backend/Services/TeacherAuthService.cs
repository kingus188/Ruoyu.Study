namespace TeacherWebApi.Services;

public class TeacherAuthService
{
    private readonly HashSet<string> _allowedPhones;

    public TeacherAuthService(IConfiguration configuration)
    {
        var phones = configuration.GetSection("TeacherAuth:AllowedPhones").Get<string[]>()
            ?? Array.Empty<string>();
        _allowedPhones = new HashSet<string>(phones, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsTeacherPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return false;
        return _allowedPhones.Contains(phone);
    }
}
