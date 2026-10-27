namespace Ruoyu.Study.Student.Domain.Tests;

internal sealed class LearningTestClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
