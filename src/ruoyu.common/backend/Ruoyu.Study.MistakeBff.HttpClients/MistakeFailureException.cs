using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>A safe consumer outcome; never contains remote body, URI or inner exception.</summary>
public sealed class MistakeFailureException : JsonException
{
    internal MistakeFailureException(string kind, int statusCode = 502, string? message = null)
        : base(message ?? "Mistake request failed.")
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public string Kind { get; }
    public int StatusCode { get; }
    public string PublicMessage => StatusCode switch
    {
        400 => "错题请求无效",
        409 => "错题操作与当前状态冲突",
        _ => "错题服务暂时不可用，操作结果可能尚未确认"
    };
}
