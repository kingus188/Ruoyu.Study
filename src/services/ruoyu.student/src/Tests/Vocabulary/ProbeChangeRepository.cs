using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>Real change repository with an optional hook in front of the teacherAdjustedAt query.</summary>
internal sealed class ProbeChangeRepository(StudentDbContext dbContext) : IVocabPlanChangeRepository
{
    private readonly VocabPlanChangeRepository _inner = new(dbContext);

    public Func<CancellationToken, Task>? BeforeQuery { get; set; }

    public Task AddAsync(VocabPlanChangeModel change, CancellationToken cancellationToken = default) =>
        _inner.AddAsync(change, cancellationToken);

    public async Task<DateTimeOffset?> FindLatestTeacherUpdateAtAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        if (BeforeQuery is not null)
        {
            await BeforeQuery(cancellationToken);
        }
        return await _inner.FindLatestTeacherUpdateAtAsync(planId, cancellationToken);
    }
}
