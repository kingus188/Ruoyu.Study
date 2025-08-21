using System;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class ImageTool
{
    public static byte[] FromBase64(string strBase64)
    {
        if (string.IsNullOrEmpty(strBase64))
        {
            return null;
        }

        const string flag = "base64,";
        byte[] imageData;
        if (strBase64.Contains(flag))
        {
            var indexBase64 = strBase64.IndexOf(flag, StringComparison.Ordinal);
            var imageStr = strBase64.Substring(indexBase64 + 7);
            imageData = Convert.FromBase64String(imageStr);
        }
        else
        {
            imageData = Convert.FromBase64String(strBase64);
        }

        return imageData;
    }

    public static string ToBase64(byte[] imageData)
    {
        if(imageData == null 
            || imageData.Length < 1)
        {
            return null;
        }

        return Convert.ToBase64String(imageData);
    }
}