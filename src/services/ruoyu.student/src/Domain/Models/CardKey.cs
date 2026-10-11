namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 记忆卡键（不含 studentId 的词义维度键）。
/// </summary>
public sealed record CardKey(string WordKey, string MeaningKey);
