using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Api;

public static class RuoyuStudyApi
{
    public static List<MistakeDto> QueryMistake(this WebApiClient self,
        string stuId, QueryMistakeDto request)
    {
        var ret = self.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/query?stu={stuId}", request);
        return ret.Item2;
    }
}