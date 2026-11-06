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

    /// <summary>Which of the given account ids already are assistants, in one query.</summary>
    public virtual HashSet<string> GetAssistantUserIds(IReadOnlyCollection<string> userIds)
    {
        if (userIds.Count == 0) return [];
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        return db.AssistantAccounts.Where(t => t.UserId != null && userIds.Contains(t.UserId)).Select(t => t.UserId!).ToHashSet();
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
        // Order by Id (auto-increment) which is monotonically increasing,
        // equivalent to CreatedAt descending order.
        return db.AssistantAccounts
            .Include(t => t.Subjects)
            .OrderByDescending(t => t.Id)
            .ToList();
    }

    public virtual (List<AssistantAccount> Items, int Total) GetAssistantsPage(
        string? keyword,
        int? subject,
        int page,
        int pageSize)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        var query = db.AssistantAccounts.AsNoTracking().AsQueryable();

        var normalizedKeyword = keyword?.Trim().ToLower();
        if (!string.IsNullOrEmpty(normalizedKeyword))
        {
            query = query.Where(a =>
                (a.UserId != null && a.UserId.ToLower().Contains(normalizedKeyword)) ||
                a.Phone.ToLower().Contains(normalizedKeyword) ||
                (a.Username != null && a.Username.ToLower().Contains(normalizedKeyword)));
        }

        if (subject.HasValue)
        {
            query = query.Where(a => a.Subjects.Any(s => s.Subject == subject.Value));
        }

        var total = query.Count();
        var items = query
            .Include(a => a.Subjects)
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return (items, total);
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

}
