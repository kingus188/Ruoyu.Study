using System.Globalization;

namespace TeacherWebApi.Services;

/// <summary>One bounded queue shared by all teachers and both daily modules in this process.</summary>
public sealed class StudentStatisticsBudget : IDisposable
{
    private readonly SemaphoreSlim _gate;
    private readonly int _queueLimit;
    private readonly TimeSpan _wait;
    private int _waiting;

    public StudentStatisticsBudget(IConfiguration configuration)
    {
        _gate = new SemaphoreSlim(Read(configuration, "MaxConcurrency", 4, 1, 32));
        _queueLimit = Read(configuration, "QueueLimit", 64, 1, 1024);
        _wait = TimeSpan.FromSeconds(Read(configuration, "QueueTimeoutSeconds", 2, 1, 30));
    }

    public async Task<IDisposable?> TryAcquireAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_gate.Wait(0, ct)) return new Lease(_gate);
        if (Interlocked.Increment(ref _waiting) > _queueLimit)
        { Interlocked.Decrement(ref _waiting); return null; }
        try
        {
            return await _gate.WaitAsync(_wait, ct).ConfigureAwait(false) ? new Lease(_gate) : null;
        }
        finally { Interlocked.Decrement(ref _waiting); }
    }

    private static int Read(IConfiguration configuration, string key, int fallback, int min, int max)
    {
        var raw = configuration["Teacher:Statistics:" + key];
        if (raw is null) return fallback;
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
            ? value : throw new InvalidOperationException("Teacher statistics request budget is invalid.");
    }

    public void Dispose() => _gate.Dispose();

    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? _gate = gate;
        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }
}
