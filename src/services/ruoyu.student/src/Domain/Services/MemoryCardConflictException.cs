namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>
/// 同一张记忆卡的并发评分冲突（乐观版本校验失败或建卡唯一键竞争）。
/// 由 StudentDbContext 在保存时把 EF 冲突翻译为本领域异常，调用方可重试一次。
/// </summary>
public sealed class MemoryCardConflictException : Exception
{
    public MemoryCardConflictException()
        : base("The memory card was modified concurrently; retry the review.")
    {
    }
}
