using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class MistakeApiClient
{
    public static List<MistakeDto> MistakeQuery(this WebApiClient self,
        string stu, QueryMistakeDto request)
    {
        var ret = self.PostWithToken<QueryMistakeDto, List<MistakeDto>>($"Mistake/query?stu={stu}", request);
        return ret.Item2;
    }

    public static MistakeDto MistakeDetail(this WebApiClient self, 
        string mistakeId, string stu, bool compress)
    {
        var ret = self.GetWithToken<MistakeDto>($"Mistake/Detail?mistakeId={mistakeId}&stu={stu}&compress={compress}");
        return ret.Item2;
    }

    public static string MistakeRedo(this WebApiClient self, 
        List<string> mistakes, string stu)
    {
        var ret = self.PostWithToken<List<string>, string>($"Mistake/Redo/manual?stu={stu}", mistakes);
        return ret.Item2;
    }
}