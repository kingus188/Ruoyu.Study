using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class TaskApiClient
{
    public static List<TaskInfoDto> TaskUnfinished(this WebApiClient self,
        string stu)
    {
        var ret = self.GetWithToken<List<TaskInfoDto>>($"Task/Unfinished?stu={stu}");
        return ret.Item2;
    }

    public static List<TaskItemDto> TaskDetails(this WebApiClient self, 
        string stu, string taskId)
    {
        var ret = self.GetWithToken<List<TaskItemDto>>($"Task/Detail?id={taskId}&stu={stu}");
        return ret.Item2;
    }

    public static string TaskCommit(this WebApiClient self, 
        string stu, TaskCommitDto data)
    {
        var ret = self.PostWithToken($"Task/Commit?stu={stu}", data);
        return ret.Item2;
    }

    public static bool TaskGrading(this WebApiClient self, 
        string stu, TaskGradingDto data)
    {
        var ret = self.PostWithToken<TaskGradingDto, bool>($"Task/Check/Grading?stu={stu}", data);
        return ret.Item2;
    }
}