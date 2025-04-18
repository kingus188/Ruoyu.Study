using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Api;

internal static class LibraryApiClient
{
    public static QuestionDto GetQuestion(this WebApiClient self,
        int grade, int subject, string id)
    {
        var ret = self.GetWithToken<QuestionDto>($"Library?grade={grade}&subject={subject}&id={id}");
        return ret.Item2;
    }
}