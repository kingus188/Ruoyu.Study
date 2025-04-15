using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;

namespace Ruoyu.Study.Client.Api;

internal static class TaskApiClient
{
    public static List<TaskDto> TaskUnfinished(this WebApiClient self,
        string stuId)
    {
        var ret = self.GetWithToken<List<TaskDto>>($"Task/Unfinished?stu={stuId}");
        return ret.Item2;
    }
}