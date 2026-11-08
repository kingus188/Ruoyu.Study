using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.AdminConsole;

/// <summary>The console API's failure envelope, in the Portals' <c>{ success, errorCode, message }</c> shape.</summary>
internal static class AdminConsoleResponses
{
    public static Task WriteAsync(HttpResponse response, int statusCode, string errorCode, CancellationToken cancellationToken)
    {
        response.StatusCode = statusCode;
        response.Headers.CacheControl = "no-store";
        return response.WriteAsJsonAsync(new { success = false, errorCode, message = Message(errorCode) }, cancellationToken);
    }

    private static string Message(string errorCode) => errorCode switch
    {
        "sign_in_unavailable" => "管理端暂不可用",
        "unauthorized" => "请先以管理员身份登录",
        "csrf_invalid" => "页面已过期，请刷新后重试",
        _ => "没有管理员权限"
    };
}
