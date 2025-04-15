using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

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
        string taskId, string stu)
    {
        var ret = self.GetWithToken<List<TaskItemDto>>($"Task/Detail?id={taskId}&stu={stu}");
        return ret.Item2;
    }
}