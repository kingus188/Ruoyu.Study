namespace Ruoyu.Study.Shared.Constants;

/// <summary>
/// 学科相关的常量定义
/// </summary>
public static class SubjectConstants
{
    /// <summary>
    /// 所有学科的显示名称
    /// </summary>
    public static readonly Dictionary<int, string> DisplayNames = new()
    {
        { 1, "语文" },
        { 2, "数学" },
        { 3, "英语" },
        { 4, "物理" },
        { 5, "化学" },
        { 6, "生物" },
        { 7, "历史" },
        { 8, "地理" },
        { 9, "政治" }
    };

    /// <summary>
    /// 获取学科显示名称
    /// </summary>
    public static string GetDisplayName(int subject) =>
        DisplayNames.TryGetValue(subject, out var name) ? name : "未知";
}