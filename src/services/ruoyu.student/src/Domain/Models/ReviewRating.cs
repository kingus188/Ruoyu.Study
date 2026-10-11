namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 评分等级。数值与 py-fsrs 参考实现的 Rating 一致。
/// Easy 仅保留枚举完整性，领域服务拒绝该评分（IKKT3Y 技术决定：不使用 Easy）。
/// </summary>
public enum ReviewRating
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4,
}
