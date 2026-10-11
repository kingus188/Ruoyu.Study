using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

/// <summary>
/// 记忆卡评分日志仓储接口（只追加）。
/// </summary>
public interface IMemoryReviewLogRepository
{
    Task AddAsync(MemoryReviewLogModel log, CancellationToken cancellationToken = default);
}
