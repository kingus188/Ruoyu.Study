using Microsoft.EntityFrameworkCore;
using TeacherWebApi.Database.Entity;

namespace TeacherWebApi.Database;

public class TeacherDbService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TeacherDbService> _logger;

    public TeacherDbService(IServiceProvider serviceProvider, ILogger<TeacherDbService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public bool IsTeacherByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Any(t => t.Phone == phone);
    }

    public bool IsTeacherByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Any(t => t.UserId == userId);
    }

    public void UpdateUserId(string phone, string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
        if (account != null && (account.UserId == null || account.UserId != userId))
        {
            account.UserId = userId;
            account.UpdatedAt = DateTimeOffset.UtcNow;
            db.SaveChanges();
        }
    }

    public List<TeacherAccount> GetAllTeachers()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.OrderByDescending(t => t.CreatedAt).ToList();
    }

    public TeacherAccount? GetByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
    }

    public TeacherAccount AddTeacher(string phone, int subject, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = new TeacherAccount
        {
            Phone = phone,
            Username = username,
            Subject = subject,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.TeacherAccounts.Add(account);
        db.SaveChanges();
        return account;
    }

    public TeacherAccount? GetByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
    }

    public TeacherAccount AddTeacherByUserId(string userId, int subject, string? phone = null, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = new TeacherAccount
        {
            UserId = userId,
            Phone = phone ?? string.Empty,
            Username = username,
            Subject = subject,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.TeacherAccounts.Add(account);
        db.SaveChanges();
        return account;
    }

    public bool RemoveTeacherByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return false;
        db.TeacherAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public bool RemoveTeacher(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
        if (account == null) return false;
        db.TeacherAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public int GetSubjectByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
        return account?.Subject ?? 0;
    }

    public int GetSubjectByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
        return account?.Subject ?? 0;
    }

    public TeacherAccount? SetSubjectByUserId(string userId, int subject)
    {
        if (subject < 0 || subject > 9)
        {
            _logger.LogWarning("Invalid subject value: {Subject} for user: {UserId}", subject, userId);
            return null;
        }

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;
        account.Subject = subject;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();
        return account;
    }

    public TeacherAccount? SetSubjectByPhone(string phone, int subject)
    {
        if (subject < 0 || subject > 9)
        {
            _logger.LogWarning("Invalid subject value: {Subject} for phone: {Phone}", subject, phone);
            return null;
        }

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
        if (account == null) return null;
        account.Subject = subject;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();
        return account;
    }
}
