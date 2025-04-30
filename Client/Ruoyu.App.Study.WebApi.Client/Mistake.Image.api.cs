using Qz.Infra.Auth.WebApi.Client;
using Ruoyu.App.Study.Dto;
using System;
using System.Collections.Generic;

namespace Ruoyu.App.Study.WebApi.Client;

public static class MistakeImageApi
{
    public enum EnumImageAction
    {
        Upload = 0,
        Enhance = 1,
        Erase = 2
    }

    public static string GetName(int actionType)
    {
        return actionType switch
        {
            0 => "上传原题",
            1 => "平整黑白",
            2 => "字迹抹除",
            _ => "未知操作"
        };
    }

    public static List<MistakeProcessLogDto> Logs(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, List<MistakeProcessLogDto>>($"Mistake/Img/Logs?stu={stu}",
            new { Value = mistakeId });
        return ret.Item2;
    }

    public static MistakeProcessLogDto LogDetail(string logId, string stu)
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

    public static MistakeProcessLogDto Enhance(MistakeImgLogDto dto, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<MistakeImgLogDto, MistakeProcessLogDto>($"Mistake/Img/Enhance?stu={stu}", dto);
        return ret.Item2;
    }

    public static MistakeProcessLogDto Erase(MistakeImgLogDto dto, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<MistakeImgLogDto, MistakeProcessLogDto>($"Mistake/Img/Erase?stu={stu}", dto);
        return ret.Item2;
    }

    public static string TurnLeft(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, string>($"Mistake/Img/TurnLeft?stu={stu}",
            new { Value = mistakeId });
        return ret.Item2;
    }

    public static string TurnRight(string mistakeId, string stu)
    {
        var ret = WebApiClient.Instance.PostWithToken<object, string>($"Mistake/Img/TurnRight?stu={stu}",
            new { Value = mistakeId });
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