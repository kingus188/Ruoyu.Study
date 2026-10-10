using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

/// <summary>
/// 记忆卡仓储接口。
/// </summary>
public interface IMemoryCardRepository
{
    /// <summary>按卡键读取卡；不存在返回 null。</summary>
    Task<MemoryCardModel?> FindAsync(Guid studentId, string wordKey, string meaningKey, CancellationToken cancellationToken = default);

    /// <summary>新增卡（首次评分创建）。</summary>
    Task AddAsync(MemoryCardModel card, CancellationToken cancellationToken = default);

    /// <summary>按乐观版本更新卡。</summary>
    Task UpdateAsync(MemoryCardModel card, CancellationToken cancellationToken = default);

    /// <summary>读取学生的到期卡（due_at &lt;= now），可限定卡键集合与数量，按到期时间升序。</summary>
    Task<List<MemoryCardModel>> GetDueAsync(Guid studentId, DateTimeOffset now, IReadOnlyCollection<CardKey>? keys = null, int limit = 100, CancellationToken cancellationToken = default);
}
