using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class MistakeApiClient
{
    public static List<MistakeDto> Query(string stu, QueryMistakeDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/query?stu={stu}", request);
        return ret.Item2;
    }

    public static MistakeDto Detail(string mistakeId, string stu, bool compress)
    {
        var ret = WebApiClient.Instance.GetWithToken<MistakeDto>($"Mistake/Detail?mistakeId={mistakeId}&stu={stu}&compress={compress}");
        return ret.Item2;
    }

    public static List<MistakeProcessLogDto> ImageLogs(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, List<MistakeProcessLogDto>>($"Mistake/Img/Logs?stu={stu}",
            new { Value = mistakeId });
        return ret.Item2;
    }

    public static string Redo(List<string> mistakes, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<List<string>, string>($"Mistake/Redo/manual?stu={stu}", mistakes);
        return ret.Item2;
    }
}