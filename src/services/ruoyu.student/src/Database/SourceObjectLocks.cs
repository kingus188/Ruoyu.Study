using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Common.Oss;

namespace Ruoyu.Study.Student.Database;

internal static class SourceObjectLocks
{
    internal static StudentDbContext FreshContext(StudentDbContext context) =>
        new(new DbContextOptionsBuilder<StudentDbContext>(context.ContextOptions).UseNpgsql(context.Database.GetConnectionString(),
            options => options.CommandTimeout(30)).Options);

    internal static async Task AcquireAsync(StudentDbContext context, IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", cancellationToken);
        foreach (var key in keys.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            // Hash collisions serialize extra keys; the reference check still compares exact logical keys.
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes("Student/source-key/v1\0" + key));
            var lockId = BinaryPrimitives.ReadInt64BigEndian(digest);
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", cancellationToken);
        }
    }

    internal static bool IsCapturable(string key) =>
        (key.StartsWith("uploads/", StringComparison.Ordinal) || key.StartsWith("mistakes/", StringComparison.Ordinal)) &&
        // The legacy handoff requires a separate target copy and cannot acquire a shared original.
        !key.StartsWith("uploads/originals/", StringComparison.OrdinalIgnoreCase) &&
        !key.StartsWith("uploads/staging/", StringComparison.Ordinal) &&
        !key.StartsWith("uploads/thumbnails/", StringComparison.Ordinal) &&
        !key.StartsWith("uploads/homework/", StringComparison.Ordinal) &&
        !key.Split('/').Any(segment => segment is ".." or "." or "") &&
        !key.Any(character => character == '\0' || character == '\\' || char.IsControl(character)) &&
        !ThumbnailHelper.IsThumbnailPath(key) && HasValidSurrogates(key);

    private static bool HasValidSurrogates(string key)
    {
        for (var index = 0; index < key.Length; index++)
        {
            if (char.IsHighSurrogate(key[index]))
            { if (++index == key.Length || !char.IsLowSurrogate(key[index])) return false; }
            else if (char.IsLowSurrogate(key[index])) return false;
        }
        return true;
    }
}
