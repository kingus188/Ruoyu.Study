using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.App.Study.WebApi.Client;

public static class MistakeApi
{
    public static bool Commit(string stu, AddMistakeDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<AddMistakeDto, bool>($"Mistake/Commit?stu={stu}", request);
        return ret.Item2;
    }

    public static bool Delete(string stu, string mistakeId)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, bool>($"Mistake/Delete?stu={stu}", new { Value = mistakeId });
        return ret.Item2;
    }

    public static bool Update(string stu, MistakeDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<MistakeDto, bool>($"Mistake/Update?stu={stu}", request);
        return ret.Item2;
    }

    public static List<MistakeDto> Query(string stu, QueryMistakeDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/Query?stu={stu}", request);
        return ret.Item2;
    }

    public static MistakeDto Detail(string mistakeId, string stu, bool compress)
    {
        var ret = WebApiClient.Instance.GetWithToken<MistakeDto>($"Mistake/Detail?mistakeId={mistakeId}&stu={stu}&compress={compress}");
        return ret.Item2;
    }

    public static string Redo(List<string> mistakes, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<List<string>, string>($"Mistake/Redo/manual?stu={stu}", mistakes);
        return ret.Item2;
    }
}