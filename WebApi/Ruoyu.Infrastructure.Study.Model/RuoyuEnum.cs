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
            {(int)EnumSubject.Math, "数学" },
            {(int)EnumSubject.Chinese, "语文" },
            {(int)EnumSubject.English, "英语" },
            {(int)EnumSubject.Physics, "物理" },
            {(int)EnumSubject.Chemistry, "化学" },
            {(int)EnumSubject.Biology, "生物" },
            {(int)EnumSubject.Geography, "地理" }
        };
    }
}

public enum EnumImageAction
{
    Upload = 0,
    Enhance = 1,
    Erase = 2
}