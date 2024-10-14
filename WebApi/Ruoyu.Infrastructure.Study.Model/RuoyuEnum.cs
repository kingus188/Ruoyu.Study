using System.Collections.Generic;

namespace Ruoyu.Infrastructure.Study.Model;

public enum EnumSubject
{
    Math = 1,
    Chinese = 2,
    English = 3,
    Physics = 4,
    Chemistry = 5,
    Biology = 6,
    Geography = 7
}

public static class EnumSubjectExt
{
    public static Dictionary<int, string> ToDictionary()
    {
        return new Dictionary<int, string>
        {
            {1, "数学" },
            {2, "语文" },
            {3, "英语" },
            {4, "物理" },
            {5, "化学" },
            {6, "生物" },
            {7, "地理" }
        };
    }
}

public enum EnumGrade
{
    One = 1,
    Two = 2,
    Three = 3,
    Four = 4,
    Five = 5,
    Six = 6,
    Seven = 7,
    Eight = 8,
    Nine = 9,
    Ten = 10,
    Eleven = 11,
    Twelve = 12
}