using System.Globalization;
using System.Text;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Service.Dtos;

namespace Ruoyu.Study.Student.Service;

public sealed class ProcessingUploadScanService
{
    private static readonly TimeSpan CursorLifetime = TimeSpan.FromHours(24);
    private readonly IImageUploadRecordRepository _records;

    public ProcessingUploadScanService(IImageUploadRecordRepository records) => _records = records;

    public async Task<ProcessingUploadScanResult> ScanAsync(string? cursor, int pageSize, CancellationToken cancellationToken)
    {
        if (pageSize is < 1 or > 100)
            throw new ArgumentException("Page size must be between 1 and 100.", nameof(pageSize));

        var now = await _records.GetDatabaseTimeAsync(cancellationToken).ConfigureAwait(false);
        var position = cursor is null ? new Position(now, null, null) : Parse(cursor, now);
        var records = await _records.ScanProcessingAsync(position.Fence, position.CreatedAt, position.Id,
            pageSize + 1, cancellationToken).ConfigureAwait(false);

        var hasMore = records.Count > pageSize;
        var items = records.Take(pageSize).ToList();
        var last = items.LastOrDefault();

        return new ProcessingUploadScanResult
        {
            Items = items.Select(StudentDtoMapper.ToUploadRecordDto).ToList(),
            HasMore = hasMore,
            NextCursor = hasMore && last is not null
                ? Encode(new Position(position.Fence, last.CreatedAt, last.Id))
                : null
        };
    }

    private static string Encode(Position position)
    {
        var raw = FormattableString.Invariant($"1|{position.Fence.UtcTicks}|{position.CreatedAt!.Value.UtcTicks}|{position.Id!.Value:N}");
        return Convert.ToBase64String(Encoding.ASCII.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static Position Parse(string cursor, DateTimeOffset now)
    {
        if (cursor.Length is < 1 or > 128 || cursor.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
            throw new ArgumentException("Invalid or expired cursor.", nameof(cursor));
        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/').PadRight((cursor.Length + 3) / 4 * 4, '=');
            var parts = Encoding.ASCII.GetString(Convert.FromBase64String(padded)).Split('|');
            if (parts.Length != 4 || parts[0] != "1" ||
                !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var fenceTicks) ||
                !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var createdTicks) ||
                !Guid.TryParseExact(parts[3], "N", out var id) || id == Guid.Empty)
                throw new FormatException();

            var fence = new DateTimeOffset(fenceTicks, TimeSpan.Zero);
            var created = new DateTimeOffset(createdTicks, TimeSpan.Zero);
            if (fence > now || now - fence > CursorLifetime)
                throw new FormatException();
            return new Position(fence, created, id);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
        {
            throw new ArgumentException("Invalid or expired cursor.", nameof(cursor));
        }
    }

    private sealed record Position(DateTimeOffset Fence, DateTimeOffset? CreatedAt, Guid? Id);
}

public sealed class ProcessingUploadScanResult
{
    public List<UploadRecordDto> Items { get; set; } = new();
    public bool HasMore { get; set; }
    public string? NextCursor { get; set; }
}
