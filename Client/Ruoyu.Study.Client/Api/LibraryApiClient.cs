using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Api;

internal static class LibraryApiClient
{
    public static QuestionDto Get(int grade, int subject, string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<QuestionDto>($"Library?grade={grade}&subject={subject}&id={id}");
        return ret.Item2;
    }
}