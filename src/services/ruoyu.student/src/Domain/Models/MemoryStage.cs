namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 记忆阶段（对记忆卡 stability 的展示分类，阈值可配置；New 仅在无卡时返回）。
/// 状态规则以 ADR-0019 统一语义模型为准，本枚举不复制规则细节。
/// </summary>
public enum MemoryStage
{
    New = 0,
    Learning = 1,
    Familiar = 2,
    Mastered = 3,
}
