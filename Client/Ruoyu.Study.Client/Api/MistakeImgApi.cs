using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System;
using System.Collections.Generic;

namespace Ruoyu.Study.Client.Api;

internal static class MistakeImgApi
{
    public static List<MistakeProcessLogDto> Logs(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, List<MistakeProcessLogDto>>($"Mistake/Img/Logs?stu={stu}",
            new { Value = mistakeId });
        return ret.Item2;
    }

    public static MistakeProcessLogDto Log(string logId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, MistakeProcessLogDto>($"Mistake/Img/Logs/Detail?stu={stu}",
            new { Value = logId });
        return ret.Item2;
    }

    public static MistakeProcessLogDto Upload(string mistakeId, byte[] image, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<MistakeImgUploadDto, MistakeProcessLogDto>($"Mistake/Img/Upload?stu={stu}",
            new MistakeImgUploadDto
            {
                MistakeId = mistakeId,
                ImageData = Convert.ToBase64String(image)
            });
        return ret.Item2;
    }

    public static bool Accept(string logId, string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<MistakeImgLogDto, bool>($"Mistake/Img/Accept?stu={stu}",
            new MistakeImgLogDto
            {
                ProcessLogId = logId,
                MistakeId = mistakeId,
            });
        return ret.Item2;
    }
}