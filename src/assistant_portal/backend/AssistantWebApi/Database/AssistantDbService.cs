using Microsoft.EntityFrameworkCore;
using AssistantWebApi.Database.Entity;

namespace AssistantWebApi.Database;

public class AssistantDbService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AssistantDbService> _logger;

    public AssistantDbService(IServiceProvider serviceProvider, ILogger<AssistantDbService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public virtual bool IsAssistantByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        return db.AssistantAccounts.Any(t => t.Phone == phone);
    }

    public virtual bool IsAssistantByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        return db.AssistantAccounts.Any(t => t.UserId == userId);
    }

    public virtual void UpdateUserId(string phone, string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.Include(t => t.Subjects).FirstOrDefault(t => t.Phone == phone);

        // If not found by phone, try by userId and back-fill the phone.
        if (account == null && !string.IsNullOrWhiteSpace(userId))
        {
            account = db.AssistantAccounts.Include(t => t.Subjects).FirstOrDefault(t => t.UserId == userId);
        }

        if (account == null) return;

        var changed = false;
        if (string.IsNullOrWhiteSpace(account.Phone) || account.Phone != phone)
        {
            account.Phone = phone;
            changed = true;
        }
        if (account.UserId == null || account.UserId != userId)
        {
            account.UserId = userId;
            changed = true;
        }
        if (changed)
        {
            account.UpdatedAt = DateTimeOffset.UtcNow;
            db.SaveChanges();
        }
    }

    public virtual List<AssistantAccount> GetAllAssistants()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        // Order by Id (auto-increment) instead of CreatedAt (DateTimeOffset) to support
        // SQLite EF Core provider which cannot translate DateTimeOffset in ORDER BY.
        // Id is monotonically increasing, equivalent to CreatedAt descending order.
        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .OrderByDescending(t => t.Id)
            .ToList();
    }

    public virtual AssistantAccount? GetByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Phone == phone);
    }

    public virtual AssistantAccount AddAssistant(string phone, List<int> subjects, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = new AssistantAccount
        {
            Phone = phone,
            Username = username,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.AssistantAccounts.Add(account);
        db.SaveChanges();

        foreach (var subject in subjects)
        {
            var assistantSubject = new AssistantSubject
            {
                AssistantId = account.Id,
                Subject = subject,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AssistantSubjects.Add(assistantSubject);
        }
        db.SaveChanges();

        account.Subjects = db.AssistantSubjects.Where(s => s.AssistantId == account.Id).ToList();
        return account;
    }

    public virtual AssistantAccount? GetByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
    }

    public virtual AssistantAccount AddAssistantByUserId(string userId, List<int> subjects, string? phone = null, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = new AssistantAccount
        {
            UserId = userId,
            Phone = phone ?? string.Empty,
            Username = username,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.AssistantAccounts.Add(account);
        db.SaveChanges();

        foreach (var subject in subjects)
        {
            var assistantSubject = new AssistantSubject
            {
                AssistantId = account.Id,
                Subject = subject,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AssistantSubjects.Add(assistantSubject);
        }
        db.SaveChanges();

        account.Subjects = db.AssistantSubjects.Where(s => s.AssistantId == account.Id).ToList();
        return account;
    }

    public virtual bool RemoveAssistantByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return false;

        // Cascade: remove student associations before removing the account.
        var studentLinks = db.AssistantStudents.Where(s => s.AssistantId == account.Id).ToList();
        if (studentLinks.Count > 0)
        {
            db.AssistantStudents.RemoveRange(studentLinks);
        }

        db.AssistantAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public virtual bool RemoveAssistant(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.Phone == phone);
        if (account == null) return false;
        db.AssistantAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public virtual List<int> GetSubjectsByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var subjects = db.AssistantSubjects
            .Where(s => s.Assistant.UserId == userId)
            .Select(s => s.Subject)
            .ToList();
        return subjects;
    }

    public virtual List<int> GetSubjectsByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var subjects = db.AssistantSubjects
            .Where(s => s.Assistant.Phone == phone)
            .Select(s => s.Subject)
            .ToList();
        return subjects;
    }

    public virtual AssistantAccount? SetSubjectsByUserId(string userId, List<int> subjects)
    {
        foreach (var s in subjects)
        {
            if (s < 1 || s > 9)
            {
                _logger.LogWarning("Invalid subject value: {Subject} for user: {UserId}", s, userId);
                return null;
            }
        }

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        var existingSubjects = account.Subjects.Select(s => s.Subject).ToHashSet();
        var newSubjects = subjects.ToHashSet();

        var toRemove = account.Subjects.Where(s => !newSubjects.Contains(s.Subject)).ToList();
        foreach (var s in toRemove)
        {
            db.AssistantSubjects.Remove(s);
        }

        foreach (var subject in subjects)
        {
            if (!existingSubjects.Contains(subject))
            {
                var assistantSubject = new AssistantSubject
                {
                    AssistantId = account.Id,
                    Subject = subject,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.AssistantSubjects.Add(assistantSubject);
            }
        }

        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();

        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }

    public virtual AssistantAccount? AddSubjectByUserId(string userId, int subject)
    {
        if (subject < 1 || subject > 9)
        {
            _logger.LogWarning("Invalid subject value: {Subject} for user: {UserId}", subject, userId);
            return null;
        }

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        if (account.Subjects.Any(s => s.Subject == subject))
        {
            return account;
        }

        var assistantSubject = new AssistantSubject
        {
            AssistantId = account.Id,
            Subject = subject,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.AssistantSubjects.Add(assistantSubject);
        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();

        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }

    public virtual AssistantAccount? RemoveSubjectByUserId(string userId, int subject)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        var assistantSubject = account.Subjects.FirstOrDefault(s => s.Subject == subject);
        if (assistantSubject != null)
        {
            db.AssistantSubjects.Remove(assistantSubject);
            account.UpdatedAt = DateTimeOffset.UtcNow;
            db.SaveChanges();
        }

        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }

    // ========== Student associations ==========

    public virtual List<string> GetStudentsByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return new List<string>();

        return db.AssistantStudents
            .Where(s => s.AssistantId == account.Id)
            .Select(s => s.StudentId)
            .ToList();
    }

    public virtual List<string> SetStudentsByUserId(string userId, List<string> studentIds)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return new List<string>();

        // Remove existing associations, then add new ones.
        var existing = db.AssistantStudents.Where(s => s.AssistantId == account.Id).ToList();
        if (existing.Count > 0)
        {
            db.AssistantStudents.RemoveRange(existing);
        }

        foreach (var studentId in studentIds.Distinct())
        {
            db.AssistantStudents.Add(new AssistantStudent
            {
                AssistantId = account.Id,
                StudentId = studentId,
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        db.SaveChanges();

        return db.AssistantStudents
            .Where(s => s.AssistantId == account.Id)
            .Select(s => s.StudentId)
            .ToList();
    }

    public virtual bool AddStudentByUserId(string userId, string studentId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return false;

        var exists = db.AssistantStudents
            .Any(s => s.AssistantId == account.Id && s.StudentId == studentId);
        if (exists) return true; // Idempotent

        db.AssistantStudents.Add(new AssistantStudent
        {
            AssistantId = account.Id,
            StudentId = studentId,
            CreatedAt = DateTimeOffset.UtcNow
        });
        db.SaveChanges();
        return true;
    }

    public virtual bool RemoveStudentByUserId(string userId, string studentId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return false;

        var link = db.AssistantStudents
            .FirstOrDefault(s => s.AssistantId == account.Id && s.StudentId == studentId);
        if (link == null) return false;

        db.AssistantStudents.Remove(link);
        db.SaveChanges();
        return true;
    }

    public virtual int RemoveAllStudentsByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var account = db.AssistantAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return 0;

        var links = db.AssistantStudents.Where(s => s.AssistantId == account.Id).ToList();
        if (links.Count == 0) return 0;

        db.AssistantStudents.RemoveRange(links);
        db.SaveChanges();
        return links.Count;
    }
}
