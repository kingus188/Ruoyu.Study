namespace Ruoyu.App.Study.Service.Convertor;

internal static class ImageConvertor
{
    internal static byte[] ReadFromBase64(string strBase64)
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
}