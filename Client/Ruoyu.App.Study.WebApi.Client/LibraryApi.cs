using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.App.Study.WebApi.Client;

public static class LibraryApi
{
    public static QuestionDto Get(int grade, int subject, string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<QuestionDto>($"Library?grade={grade}&subject={subject}&id={id}");
        return ret.Item2;
    }

    public static PageResultDto<QuestionDto> Query(int grade, int subject, QueryQuestionDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<QueryQuestionDto, PageResultDto<QuestionDto>>($"Library/Query?grade={grade}&subject={subject}", request);
        return ret.Item2;
    }

    public static QuestionDto Commit(int grade, int subject, AddQuestionDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<AddQuestionDto, QuestionDto>($"Library/Commit?grade={grade}&subject={subject}", request);
        return ret.Item2;
    }
}