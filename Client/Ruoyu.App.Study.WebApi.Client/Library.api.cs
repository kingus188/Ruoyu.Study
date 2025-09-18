using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.App.Study.WebApi.Client;

public static class LibraryApi
{
    /// <summary>
    /// 根据年级、学科和题目ID获取题目详情
    /// </summary>
    public static QuestionDto Get(int grade, int subject, string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<QuestionDto>($"Library?grade={grade}&subject={subject}&id={id}");
        return ret.Data;
    }

    /// <summary>
    /// 分页查询题目列表
    /// </summary>
    public static PageResultDto<QuestionDto> Query(int grade, int subject, QueryQuestionDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<PageResultDto<QuestionDto>>($"Library/Query?grade={grade}&subject={subject}", request);
        return ret.Data;
    }

    /// <summary>
    /// 提交新题目
    /// </summary>
    public static QuestionDto Commit(int grade, int subject, AddQuestionDto request)
    {
        var ret = WebApiClient.Instance.PostWithToken<QuestionDto>($"Library/Commit?grade={grade}&subject={subject}", request);
        return ret.Data;
    }

    /// <summary>
    /// 给题目批量打知识点
    /// </summary>
    public static int TagKnowledge(int grade, int subject, string id, List<KnowledgeTagDto> tags)
    {
        var ret = WebApiClient.Instance.PostWithToken<int>($"Library/Tag/Add/{id}?grade={grade}&subject={subject}", tags);
        return ret.Data;
    }

    /// <summary>
    /// 移除题目的所有知识点
    /// </summary>
    public static bool RemoveAllTags(int grade, int subject, string id)
    {
        var ret = WebApiClient.Instance.PostWithToken<bool>($"Library/Tag/Remove/{id}?grade={grade}&subject={subject}", null);
        return ret.Data;
    }

    /// <summary>
    /// 根据题目ID查询关联的全部知识点
    /// </summary>
    public static List<KnowledgeDto> GetTags(int grade, int subject, string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<KnowledgeDto>>($"Library/Tag/{id}?grade={grade}&subject={subject}");
        return ret.Data;
    }

    /// <summary>
    /// 根据知识点ID分页查询题目
    /// </summary>
    public static PageResultDto<QuestionDto> GetQuestionsByKnowledge(int grade, int subject, string knowledgeId, int pageNumber = 1, int pageSize = 20)
    {
        var ret = WebApiClient.Instance.GetWithToken<PageResultDto<QuestionDto>>($"Library/Tag/With/{knowledgeId}?grade={grade}&subject={subject}&pageNumber={pageNumber}&pageSize={pageSize}");
        return ret.Data;
    }
}