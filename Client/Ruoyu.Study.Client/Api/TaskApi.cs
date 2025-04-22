using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class TaskApi
{
    public static List<TaskInfoDto> Unfinished(string stu)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<TaskInfoDto>>($"Task/Unfinished?stu={stu}");
        return ret.Item2;
    }

    public static List<TaskItemDto> Details(string stu, string taskId)
    {
        var ret = WebApiClient.Instance.GetWithToken<List<TaskItemDto>>($"Task/Detail?id={taskId}&stu={stu}");
        return ret.Item2;
    }

    public static string Commit(string stu, TaskCommitDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken($"Task/Commit?stu={stu}", data);
        return ret.Item2;
    }

    public static bool Grading(string stu, TaskGradingDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<TaskGradingDto, bool>($"Task/Check/Grading?stu={stu}", data);
        return ret.Item2;
    }

    public static List<string> Print(string stu, string taskId)
    {
        var ret = WebApiClient.Instance.PostWithToken<TaskQueryImageDto, PageResult<string>>($"Task/Print?stu={stu}", new TaskQueryImageDto
        {
            Id = taskId
        });
        return ret.Item2.Items;
    }
}

public class PageResult<T>
{
    public List<T> Items { get; set; }

    public int PageNumber { get; set; }

    public int TotalPage { get; set; }

    public int TotalCount { get; set; }
}