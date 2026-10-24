namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 计划范围中的一个书段（ADR-0019「持续计划」）：bookId + 可选有序 unitIds（null 表示整本书）。
/// 计划 scope 是有序书段列表，同一 bookId 至多一段。
/// </summary>
public sealed record VocabPlanSegment(string BookId, List<string>? UnitIds)
{
    /// <summary>与另一书段的书和单元顺序完全一致（记录类型的列表成员按引用比较，这里按值比较）。</summary>
    public bool SameAs(VocabPlanSegment other) =>
        string.Equals(BookId, other.BookId, StringComparison.Ordinal)
        && (UnitIds is null ? other.UnitIds is null : other.UnitIds is not null && UnitIds.SequenceEqual(other.UnitIds, StringComparer.Ordinal));

    /// <summary>
    /// 本段（新值）是否为 previous（旧值）的扩大或不变：整本书保持整本书；部分单元可在末尾追加单元，
    /// 或改为整本书。删除、重排单元或把整本书改为部分单元都不是扩大。
    /// </summary>
    public bool Covers(VocabPlanSegment previous)
    {
        if (!string.Equals(BookId, previous.BookId, StringComparison.Ordinal)) return false;
        if (UnitIds is null) return true;
        if (previous.UnitIds is null || UnitIds.Count < previous.UnitIds.Count) return false;
        return UnitIds.Take(previous.UnitIds.Count).SequenceEqual(previous.UnitIds, StringComparer.Ordinal);
    }
}
