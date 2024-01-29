using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Client.Study.AdminTool.Api;

internal static class PerformanceApiClient
{
    public static List<PerformanceDto> GetPerformance(this WebApiClient self,
        string stuId)
    {
        var ret = self.PostWithToken<QueryPerformanceDto, List<PerformanceDto>>("System/Performance/Query",
            new QueryPerformanceDto
            {
                StudentId = stuId,
                Begin = DateTime.Now.AddDays(-10),
                End = DateTime.Now
            });
        return ret.Item2;
    }

    public static void AddPerformance(this WebApiClient self,
        PerformanceDto dto)
    {
        self.PostWithToken("System/Performance/Add", dto);
    }
}