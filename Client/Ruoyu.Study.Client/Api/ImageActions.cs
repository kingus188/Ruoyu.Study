namespace Ruoyu.Study.Client.Api;

internal static class ImageActions
{
    internal static string GetName(int actionType)
    {
        return actionType switch
        {
            0 => "图片上传",
            1 => "黑白增强",
            2 => "字迹抹除",
            _ => "未知操作"
        };
    }
}