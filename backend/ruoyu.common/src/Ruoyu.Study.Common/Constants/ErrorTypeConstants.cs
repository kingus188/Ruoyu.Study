namespace Ruoyu.Study.Common.Constants;

public static class ErrorTypeConstants
{
    public const int MinValue = 1;
    public const int MaxValue = 6;

    public static readonly Dictionary<int, string> DisplayNames = new()
    {
        { 1, "概念理解" }, { 2, "计算错误" }, { 3, "审题不清" },
        { 4, "思路错误" }, { 5, "步骤遗漏" }, { 6, "其他" }
    };

    public static readonly Dictionary<int, string> EnglishNames = new()
    {
        { 1, "CONCEPT" }, { 2, "CALCULATION" }, { 3, "MISREAD" },
        { 4, "METHOD" }, { 5, "OMISSION" }, { 6, "OTHER" }
    };

    public static string GetDisplayName(int type) =>
        DisplayNames.TryGetValue(type, out var name) ? name : "其他";

    public static string GetEnglishName(int type) =>
        EnglishNames.TryGetValue(type, out var name) ? name : "OTHER";

    public static bool IsValid(int type) =>
        type >= MinValue && type <= MaxValue;
}
