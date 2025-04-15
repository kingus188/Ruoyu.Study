using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Api;

public static class MistakeApiClient
{
    public static List<MistakeDto> QueryMistake(this WebApiClient self,
        string stuId, QueryMistakeDto request)
    {
        var ret = self.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/query?stu={stuId}", request);
        return ret.Item2;
    }

    public static MistakeDto MistakeDetail(this WebApiClient self, 
        string mistakeId, string stuId, bool compress)
    {
        var ret = self.GetWithToken<MistakeDto>($"Mistake/Detail?mistakeId={mistakeId}&stu={stuId}&compress={compress}");
        return ret.Item2;
    }

    public static string RedoMistake(this WebApiClient self, 
        List<string> mistakes, string stuId)
    {
        var ret = self.PostWithToken<List<string>, string>($"Mistake/Redo/manual?stu={stuId}", mistakes);
        return ret.Item2;
    }
}