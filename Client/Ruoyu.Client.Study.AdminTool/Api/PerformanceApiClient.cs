using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Client.Study.AdminTool.Api;

internal static class PerformanceApiClient
{
    public static List<string> GetSubjects(this WebApiClient self)
    {
        var ret = self.GetWithToken<List<string>>("System/Performance/Subject");
        if (ret.Item1 == System.Net.HttpStatusCode.OK)
        {
            return ret.Item2;
        }
        else
        {
            return new List<string>();
        }
    }

    public static void AddPerformance(this WebApiClient self,
        AddPerformanceDto dto)
    {
        self.PostWithToken("System/Performance/Add", dto);
    }

    public static void DeletePerformance(this WebApiClient self,
        DeletePerformanceDto dto)
    {
        self.PostWithToken("System/Performance/Delete", dto);
    }

    public static void UpdatePerformance(this WebApiClient self,
        UpdatePerformanceDto dto)
    {
        self.PostWithToken("System/Performance/Update", dto);
    }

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

    internal static void AddMistake(this WebApiClient self,
        string stuId, AddMistakeDto data)
    {
        self.PostWithToken<AddMistakeDto>($"Mistake/Commit?studentId={stuId}", data);
    }

    internal static List<MistakeDto> QueryMistake(this WebApiClient self,
        QueryMistakeDto request)
    {
        var ret = self.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/query", request);
        return ret.Item2;
    }

    /***************************************/

    internal static void QueryUnSync(this WebApiClient self)
    {
        var ret = self.PostWithToken<PageQueryDto, PageResultDto<ReviewMistakeDto>>(
            "System/Mistake/QueryUnSync", new PageQueryDto());
    }

    internal static void GetMistakeDetail(this WebApiClient self)
    {
        var ret = self.GetWithToken<MistakeDto>($"System/Mistake/MistakeDetail?stuId=240813025612751&mistakeId=241111111357511");
    }
}

public class PageQueryDto
{
    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

public class ReviewMistakeDto
{
    public string Id { get; set; }

    public string StudentId { get; set; }

    public string MistakeId { get; set; }

    public int Subject { get; set; }
}

public class AddMistakeDto
{
    public int SubjectId { get; set; }

    public string ImageData { get; set; }

    public DateTime Date { get; set; }
}

public class MistakeDto : AddMistakeDto
{
    public string Id { get; set; }

    public string Comments { get; set; }
}

public class QueryMistakeDto
{
    public string StudentId { get; set; }

    public int SubjectId { get; set; }

    public DateTime Before { get; set; }

    public int TackCount { get; set; } = 5;
}