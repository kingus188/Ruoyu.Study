using System.Collections.Generic;

namespace Ruoyu.Study.Student.Domain.Models;

public enum Grade
{
    Unspecified = 0,
    Primary1 = 1,
    Primary2 = 2,
    Primary3 = 3,
    Primary4 = 4,
    Primary5 = 5,
    Primary6 = 6,
    Middle1 = 7,
    Middle2 = 8,
    Middle3 = 9,
    High1 = 10,
    High2 = 11,
    High3 = 12
}

public static class GradeDisplayNames
{
    private static readonly Dictionary<Grade, string> Names = new()
    {
        [Grade.Primary1] = "小学一年级",
        [Grade.Primary2] = "小学二年级",
        [Grade.Primary3] = "小学三年级",
        [Grade.Primary4] = "小学四年级",
        [Grade.Primary5] = "小学五年级",
        [Grade.Primary6] = "小学六年级",
        [Grade.Middle1] = "初中一年级",
        [Grade.Middle2] = "初中二年级",
        [Grade.Middle3] = "初中三年级",
        [Grade.High1] = "高中一年级",
        [Grade.High2] = "高中二年级",
        [Grade.High3] = "高中三年级",
    };

    public static string GetDisplayName(Grade grade) =>
        Names.TryGetValue(grade, out var name) ? name : grade.ToString();
}
