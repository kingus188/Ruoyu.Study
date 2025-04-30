using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System.Collections.Generic;

namespace Ruoyu.App.Study.WebApi.Client;

public static class TaskTeacherApi
{
    public static bool Grading(string stu, TaskGradingDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<TaskGradingDto, bool>($"Task/Teacher/Grading?stu={stu}", data);
        return ret.Item2;
    }

    public static string New(string stu, NewTaskDto data)
    {
        var ret = WebApiClient.Instance.PostWithToken<NewTaskDto, string>($"Task/Teacher/New?stu={stu}", data);
        return ret.Item2;
    }
}