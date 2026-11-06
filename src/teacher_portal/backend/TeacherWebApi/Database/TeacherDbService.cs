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

    public virtual bool IsTeacherByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Any(t => t.Phone == phone);
    }

    public virtual bool IsTeacherByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Any(t => t.UserId == userId);
    }

    /// <summary>Which of the given account ids already are teachers, in one query.</summary>
    public virtual HashSet<string> GetTeacherUserIds(IReadOnlyCollection<string> userIds)
    {
        if (userIds.Count == 0) return [];
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Where(t => t.UserId != null && userIds.Contains(t.UserId)).Select(t => t.UserId!).ToHashSet();
    }

    public virtual void UpdateUserId(string phone, string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.Include(t => t.Subjects).FirstOrDefault(t => t.Phone == phone);

        // If not found by phone, try by userId and back-fill the phone.
        if (account == null && !string.IsNullOrWhiteSpace(userId))
        {
            account = db.TeacherAccounts.Include(t => t.Subjects).FirstOrDefault(t => t.UserId == userId);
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

    public virtual List<TeacherAccount> GetAllTeachers()
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .OrderByDescending(t => t.CreatedAt)
            .ToList();
    }

    public virtual (List<TeacherAccount> Items, int Total) GetTeachersPage(
        string? keyword,
        int? subject,
        int page,
        int pageSize)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var query = db.TeacherAccounts.AsNoTracking().AsQueryable();

        var normalizedKeyword = keyword?.Trim().ToLower();
        if (!string.IsNullOrEmpty(normalizedKeyword))
        {
            query = query.Where(t =>
                (t.UserId != null && t.UserId.ToLower().Contains(normalizedKeyword)) ||
                t.Phone.ToLower().Contains(normalizedKeyword) ||
                (t.Username != null && t.Username.ToLower().Contains(normalizedKeyword)));
        }

        if (subject.HasValue)
        {
            query = query.Where(t => t.Subjects.Any(s => s.Subject == subject.Value));
        }

        var total = query.Count();
        var items = query
            .Include(t => t.Subjects)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return (items, total);
    }

    public virtual TeacherAccount? GetByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Phone == phone);
    }

    public virtual TeacherAccount AddTeacher(string phone, List<int> subjects, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = new TeacherAccount
        {
            Phone = phone,
            Username = username,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.TeacherAccounts.Add(account);
        db.SaveChanges();

        foreach (var subject in subjects)
        {
            var teacherSubject = new TeacherSubject
            {
                TeacherId = account.Id,
                Subject = subject,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.TeacherSubjects.Add(teacherSubject);
        }
        db.SaveChanges();

        account.Subjects = db.TeacherSubjects.Where(s => s.TeacherId == account.Id).ToList();
        return account;
    }

    public virtual TeacherAccount? GetByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
    }

    public virtual TeacherAccount AddTeacherByUserId(string userId, List<int> subjects, string? phone = null, string? username = null)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = new TeacherAccount
        {
            UserId = userId,
            Phone = phone ?? string.Empty,
            Username = username,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.TeacherAccounts.Add(account);
        db.SaveChanges();

        foreach (var subject in subjects)
        {
            var teacherSubject = new TeacherSubject
            {
                TeacherId = account.Id,
                Subject = subject,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.TeacherSubjects.Add(teacherSubject);
        }
        db.SaveChanges();

        account.Subjects = db.TeacherSubjects.Where(s => s.TeacherId == account.Id).ToList();
        return account;
    }

    public virtual bool RemoveTeacherByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
        if (account == null) return false;
        db.TeacherAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public virtual bool RemoveTeacher(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);
        if (account == null) return false;
        db.TeacherAccounts.Remove(account);
        db.SaveChanges();
        return true;
    }

    public virtual List<int> GetSubjectsByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var subjects = db.TeacherSubjects
            .Where(s => s.Teacher.UserId == userId)
            .Select(s => s.Subject)
            .ToList();
        return subjects;
    }

    public virtual List<int> GetSubjectsByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var subjects = db.TeacherSubjects
            .Where(s => s.Teacher.Phone == phone)
            .Select(s => s.Subject)
            .ToList();
        return subjects;
    }

    public virtual TeacherAccount? SetSubjectsByUserId(string userId, List<int> subjects)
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
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        var existingSubjects = account.Subjects.Select(s => s.Subject).ToHashSet();
        var newSubjects = subjects.ToHashSet();

        var toRemove = account.Subjects.Where(s => !newSubjects.Contains(s.Subject)).ToList();
        foreach (var s in toRemove)
        {
            db.TeacherSubjects.Remove(s);
        }

        foreach (var subject in subjects)
        {
            if (!existingSubjects.Contains(subject))
            {
                var teacherSubject = new TeacherSubject
                {
                    TeacherId = account.Id,
                    Subject = subject,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.TeacherSubjects.Add(teacherSubject);
            }
        }

        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();

        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }

    public virtual TeacherAccount? AddSubjectByUserId(string userId, int subject)
    {
        if (subject < 1 || subject > 9)
        {
            _logger.LogWarning("Invalid subject value: {Subject} for user: {UserId}", subject, userId);
            return null;
        }

        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        if (account.Subjects.Any(s => s.Subject == subject))
        {
            return account;
        }

        var teacherSubject = new TeacherSubject
        {
            TeacherId = account.Id,
            Subject = subject,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.TeacherSubjects.Add(teacherSubject);
        account.UpdatedAt = DateTimeOffset.UtcNow;
        db.SaveChanges();

        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }

    public virtual TeacherAccount? RemoveSubjectByUserId(string userId, int subject)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
        if (account == null) return null;

        var teacherSubject = account.Subjects.FirstOrDefault(s => s.Subject == subject);
        if (teacherSubject != null)
        {
            db.TeacherSubjects.Remove(teacherSubject);
            account.UpdatedAt = DateTimeOffset.UtcNow;
            db.SaveChanges();
        }

        return db.TeacherAccounts
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Id == account.Id);
    }
}
