using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;
using System.Web;

namespace Ruoyu.App.Study.WebApi.Client;

public static class Knowledge
{
    public static bool Add(AddKnowledgeDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<bool>($"Knowledge/Add", data);
        return ret.Data;
    }

    public static bool Update(KnowledgeDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<bool>($"Knowledge/Update", data);
        return ret.Data;
    }

    public static KnowledgeDto Get(string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<KnowledgeDto>($"Knowledge/{id}");
        return ret.Data;
    }

    public static List<KnowledgeDto> Search(string name)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<KnowledgeDto>>($"Knowledge?name={name}");
        return ret.Data;
    }

    public static List<KnowledgeDto> Sub(string id)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<KnowledgeDto>>($"Knowledge/sub/{id}");
        return ret.Data;
    }

    public static PageResultDto<KnowledgeDto> All(int pageNum, int pageSize)
    {
        // 注意：后端 All 方法要求 pageSize >= 10
        if (pageNum < 1 || pageSize < 10)
        {
            // 或者抛出异常，取决于客户端的错误处理策略
            // throw new ArgumentException("pageNum must be >= 1 and pageSize must be >= 10 for All method.");
            // 这里简单返回默认值或空结果，也可以根据实际情况调整
            // 为保持与后端行为一致，最好确保调用时满足条件
        }

        var ret = WebApiClient.Instance.GetWithToken<PageResultDto<KnowledgeDto>>($"Knowledge/All?pageNum={pageNum}&pageSize={pageSize}");
        return ret.Data;
    }

    /// <summary>
    /// 根据年级和科目分页查询知识点
    /// </summary>
    /// <param name="grade">年级 (可选)</param>
    /// <param name="subject">科目 (可选)</param>
    /// <param name="pageNum">页码 (默认 1)</param>
    /// <param name="pageSize">页面大小 (默认 10)</param>
    /// <returns>分页查询结果</returns>
    public static PageResultDto<KnowledgeDto> GetByGradeAndSubject(string grade = null, string subject = null, int pageNum = 1, int pageSize = 10)
    {
        // 构建查询参数
        var queryParams = HttpUtility.ParseQueryString(string.Empty);
        if (!string.IsNullOrEmpty(grade))
        {
            queryParams["grade"] = grade;
        }
        if (!string.IsNullOrEmpty(subject))
        {
            queryParams["subject"] = subject;
        }
        queryParams["pageNum"] = pageNum.ToString();
        queryParams["pageSize"] = pageSize.ToString();

        // 构建完整的 URL
        var baseUrl = "Knowledge/Filter";
        var queryString = queryParams.ToString();
        var fullUrl = string.IsNullOrEmpty(queryString) ? baseUrl : $"{baseUrl}?{queryString}";

        var ret = WebApiClient.Instance.GetWithToken<PageResultDto<KnowledgeDto>>(fullUrl);
        return ret.Data;
    }
}