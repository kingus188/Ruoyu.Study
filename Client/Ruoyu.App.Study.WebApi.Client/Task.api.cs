using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.App.Study.WebApi.Client;

public static class TaskApi
{
    public static string Commit(string stu, TaskCommitDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken($"Task/Commit?stu={stu}", data);
        return ret.Item2;
    }

    public static bool Delete(string stu, string taskId)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, bool>($"Task/Delete?stu={stu}", new { Value = taskId});
        return ret.Item2;
    }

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

    public static List<string> Print(string stu, string taskId)
    {
        var ret = WebApiClient.Instance.PostWithToken<TaskQueryImageDto, PageResultDto<string>>($"Task/Print?stu={stu}", new TaskQueryImageDto
        {
            Id = taskId
        });
        return ret.Item2.Items;
    }

    public static List<string> PrintMistake(string stu, string taskId)
    {
        var ret = WebApiClient.Instance.GetWithToken<string[]>($"Task/Print/Mistake?taskId={taskId}&stu={stu}");
        return ret.Item2.ToList();
    }
}