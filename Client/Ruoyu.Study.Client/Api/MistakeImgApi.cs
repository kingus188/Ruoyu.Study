using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class MistakeImgApi
{
    public static List<MistakeProcessLogDto> Logs(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, List<MistakeProcessLogDto>>($"Mistake/Img/Logs?stu={stu}",
            new { Value = mistakeId });
        return ret.Item2;
    }
}