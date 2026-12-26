using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Database;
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

    public virtual bool HasStudentPortalAccess(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.Any(t => t.UserId == userId && t.StudentPortalEnabled);
    }

    public async Task<bool> SetStudentPortalAccessAsync(string userId, bool enabled, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var teacher = await db.TeacherAccounts.SingleOrDefaultAsync(t => t.UserId == userId, ct);
        if (teacher == null) return false;
        teacher.StudentPortalEnabled = enabled;
        db.Entry(teacher).Property(t => t.StudentPortalEnabled).IsModified = true;
        teacher.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // The teacher record was removed or linked to another account.
            return false;
        }
    }

    public virtual async Task<bool> IsTeacherByUserIdAsync(string userId, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return await db.TeacherAccounts.AnyAsync(t => t.UserId == userId, ct);
    }

    public virtual async Task<bool> IsTeacherByPhoneAsync(string phone, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return await db.TeacherAccounts.AnyAsync(t => t.Phone == phone, ct);
    }

    public virtual async Task<List<int>> GetSubjectsByUserIdAsync(string userId, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return await db.TeacherSubjects.Where(s => s.Teacher.UserId == userId)
            .Select(s => s.Subject).ToListAsync(ct);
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
    public virtual async Task<HashSet<string>> GetTeacherUserIdsAsync(IReadOnlyCollection<string> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0) return [];
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return await db.TeacherAccounts.Where(t => t.UserId != null && userIds.Contains(t.UserId)).Select(t => t.UserId!).ToHashSetAsync(ct);
    }

    public virtual void UpdateUserId(string phone, string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = db.TeacherAccounts.FirstOrDefault(t => t.Phone == phone);

        // If not found by phone, try by userId and back-fill the phone.
        if (account == null && !string.IsNullOrWhiteSpace(userId))
        {
            account = db.TeacherAccounts.FirstOrDefault(t => t.UserId == userId);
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
            account.StudentPortalEnabled = false;
            db.Entry(account).Property(t => t.StudentPortalEnabled).IsModified = true;
            account.UserId = userId;
            changed = true;
        }
        if (changed)
        {
            account.UpdatedAt = DateTimeOffset.UtcNow;
            db.SaveChanges();
        }
    }

    public virtual async Task<(List<TeacherAccount> Items, int Total)> GetTeachersPageAsync(
        string? keyword,
        int? subject,
        int page,
        int pageSize, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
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

        var total = await query.CountAsync(ct);
        var items = await query
            .Include(t => t.Subjects)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip(PageOffset.FromPage(page, pageSize))
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public virtual TeacherAccount? GetByPhone(string phone)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.AsNoTracking()
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.Phone == phone);
    }

    public virtual TeacherAccount AddTeacher(string phone, List<int> subjects, string? username = null)
        => CreateAccount(null, phone, username, subjects);

    public virtual TeacherAccount? GetByUserId(string userId)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        return db.TeacherAccounts.AsNoTracking()
            .Include(t => t.Subjects)
            .FirstOrDefault(t => t.UserId == userId);
    }

    public virtual TeacherAccount AddTeacherByUserId(string userId, List<int> subjects, string? phone = null, string? username = null)
        => CreateAccount(userId, phone ?? string.Empty, username, subjects);

    private TeacherAccount CreateAccount(string? userId, string phone, string? username, List<int> subjects)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = new TeacherAccount { UserId = userId, Phone = phone, Username = username, CreatedAt = DateTimeOffset.UtcNow };
        ApplySubjects(account, subjects);
        db.TeacherAccounts.Add(account);
        db.SaveChanges();
        return account;
    }

    public async Task<(TeacherAccount? Account, bool PhoneInUse)> GrantAsync(
        string userId, string phone, string? username, List<int> subjects, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var matches = await db.TeacherAccounts.Include(t => t.Subjects)
            .Where(t => t.UserId == userId || t.Phone == phone).ToListAsync(ct);
        if (matches.Any(t => t.UserId == userId)) return (null, false);
        var account = matches.SingleOrDefault();
        if (account == null)
        {
            account = new TeacherAccount { Phone = phone, Username = username, CreatedAt = DateTimeOffset.UtcNow };
            db.TeacherAccounts.Add(account);
        }
        else if (!string.IsNullOrWhiteSpace(account.UserId)) return (null, true);

        // UserId is a concurrency token. A competing legacy link must abort the subject changes too.
        account.UserId = userId;
        account.StudentPortalEnabled = false;
        ApplySubjects(account, subjects);
        await db.SaveChangesAsync(ct);
        return (account, false);
    }

    public async Task<bool> RemoveTeacherByUserIdAsync(string userId, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = await db.TeacherAccounts.FirstOrDefaultAsync(t => t.UserId == userId, ct);
        if (account == null) return false;
        db.TeacherAccounts.Remove(account);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return false; }
        return true;
    }

    public async Task<bool?> RevokeLegacyAsync(string phone, CancellationToken ct)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        var account = await db.TeacherAccounts.SingleOrDefaultAsync(t => t.Phone == phone, ct);
        if (account == null) return null;
        if (!string.IsNullOrWhiteSpace(account.UserId)) return false;
        db.TeacherAccounts.Remove(account);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return false; }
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

    public async Task<TeacherAccount?> SetSubjectsByUserIdAsync(string userId, List<int> subjects, CancellationToken ct)
    {
        foreach (var s in subjects)
        {
            if (s < 1 || s > 9)
            {
                _logger.LogWarning("Invalid subject value: {Subject} for user: {UserId}", s, userId);
                return null;
            }
        }

        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
        // Serialize replacements per account across replicas. Read subjects in a second statement
        // so a waiter sees the preceding writer's committed set under READ COMMITTED.
        await using var transaction = db.Database.IsNpgsql() ? await db.Database.BeginTransactionAsync(ct) : null;
        var account = transaction == null
            ? await db.TeacherAccounts.SingleOrDefaultAsync(t => t.UserId == userId, ct)
            : await db.TeacherAccounts.FromSql($"SELECT * FROM teacher_accounts WHERE user_id = {userId} FOR UPDATE")
                .SingleOrDefaultAsync(ct);
        if (account == null) return null;
        await db.Entry(account).Collection(t => t.Subjects).LoadAsync(ct);
        ApplySubjects(account, subjects);
        await db.SaveChangesAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        return account;
    }

    private static void ApplySubjects(TeacherAccount account, List<int> subjects)
    {
        var missing = subjects.ToHashSet();
        account.Subjects.RemoveAll(s => !missing.Remove(s.Subject));
        account.UpdatedAt = DateTimeOffset.UtcNow;
        foreach (var subject in missing)
            account.Subjects.Add(new TeacherSubject { Subject = subject, CreatedAt = account.UpdatedAt });
    }
}
