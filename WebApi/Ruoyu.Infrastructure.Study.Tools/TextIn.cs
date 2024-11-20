using System.Net.Http;
using System.Net.Http.Json;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class TextIn
{
    private const string AppId = "0bdd0040ac261207b444cdacfcd2c232";
    private const string SecretCode = "bf04a31f9212d0a7b7122ab18c53a92b";

    private const string UrlErase = "https://api.textin.com/ai/service/v1/handwritten_erase";
    private const string UrlEnhance = "https://api.textin.com/ai/service/v1/crop_enhance_image";

    public static TextInResult<HandWrittenErase> HandWrittenErase(byte[] imageBytes)
    {
        return PostGetData<TextInResult<HandWrittenErase>>(imageBytes, UrlErase);
    }

    public static TextInResult<HandWrittenErase> Enhance(byte[] imageBytes)
    {
        return PostGetData<TextInResult<HandWrittenErase>>(imageBytes, UrlEnhance);
    }

    private static T PostGetData<T>(byte[] imageBytes, string url)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("x-ti-app-id", AppId);
        client.DefaultRequestHeaders.Add("x-ti-secret-code", SecretCode);
        var content = new ByteArrayContent(imageBytes);
        var response = client.PostAsync(url, content).Result;
        response.EnsureSuccessStatusCode();
        var ret = response.Content.ReadFromJsonAsync<T>().Result;
        return ret;

        //using var client = new WebClient();
        //try
        //{
        //    client.Headers.Add("x-ti-app-id", appId);
        //    client.Headers.Add("x-ti-secret-code", secretCode);
        //    var response = client.UploadData(url, img);
        //    string result = System.Text.Encoding.UTF8.GetString(response);
        //    Console.WriteLine(result);
        //}
        //catch (WebException e)
        //{
        //    Console.WriteLine(e.Status);
        //}
        //Console.ReadLine();
    }
}

public class TextInResult<T>
{
    public int Code { get; set; }

    public string Message { get; set; }

    public string Version { get; set; }

    //public string Duration { get; set; }

    public T Result { get; set; }
}

public class HandWrittenErase
{
    public string Image { get; set; }
}