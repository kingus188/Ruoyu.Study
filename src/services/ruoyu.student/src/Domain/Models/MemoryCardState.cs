namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 记忆卡的 FSRS 调度状态。Learning/Review/Relearning 数值与 py-fsrs 参考实现一致；
/// New 表示尚未评分的卡（持久化行只在首次评分时创建，库中不会出现 New）。
/// </summary>
public enum MemoryCardState
{
    New = 0,
    Learning = 1,
    Review = 2,
    Relearning = 3,
}
