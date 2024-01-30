using System;

namespace Ruoyu.Domain.Study;

public static class PerformanceService
{
    public static string GenerateId()
    {
        return DateTime.Now.ToString("yyyyMMddHHmmssfff");
    }
}