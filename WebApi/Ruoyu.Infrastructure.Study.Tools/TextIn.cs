using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class TextIn
{
    private const string AppId = "0bdd0040ac261207b444cdacfcd2c232";
    private const string SecretCode = "bf04a31f9212d0a7b7122ab18c53a92b";

    private const string UrlErase = "https://api.textin.com/ai/service/v1/handwritten_erase";
    private const string UrlEnhance = "https://api.textin.com/ai/service/v1/crop_enhance_image";

    public static TextInResult<HeHeErase> HandWrittenErase(byte[] imageBytes)
    {
        return PostGetData<TextInResult<HeHeErase>>(imageBytes, UrlErase);
    }

    public static TextInResult<HeHeEnhance> Enhance(byte[] imageBytes)
    {
        return PostGetData<TextInResult<HeHeEnhance>>(imageBytes, UrlEnhance);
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
    }
}

public class TextInResult<T>
{
    [JsonPropertyName("code")]
    public int Code { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; }

    [JsonPropertyName("version")]
    public string Version { get; set; }

    [JsonPropertyName("duration")]
    public double Duration { get; set; }

    [JsonPropertyName("result")]
    public T Result { get; set; }
}

public class HeHeErase
{
    [JsonPropertyName("image")]
    public string Image { get; set; }
}

public class HeHeEnhance
{
    [JsonPropertyName("origin_width")]
    public int OriginWidth { get; set; }

    [JsonPropertyName("origin_height")]
    public int OriginHeight { get; set; }

    [JsonPropertyName("image_list")]
    public List<HeHeEnhanceImage> Images { get; set; }
}

public class HeHeEnhanceImage : HeHeErase
{
    [JsonPropertyName("cropped_width")]
    public int CroppedWidth { get; set; }

    [JsonPropertyName("cropped_height")]
    public int CroppedHeight { get; set; }

    [JsonPropertyName("position")]
    public List<int> Position { get; set; }

    [JsonPropertyName("angle")]
    public int Angle { get; set; }
}