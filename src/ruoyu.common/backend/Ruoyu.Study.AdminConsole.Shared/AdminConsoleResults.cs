using Microsoft.AspNetCore.Mvc;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// Console controller answers in the Portals' envelope: <c>{ success: true, data }</c>, or
/// <c>{ success: false, errorCode, message }</c> with a message an administrator can act on.
/// </summary>
public static class AdminConsoleResults
{
    public static ObjectResult Ok(object? data = null)
        => new(new { success = true, data }) { StatusCode = 200 };

    public static ObjectResult Fail(int statusCode, string errorCode, string message)
        => new(new { success = false, errorCode, message }) { StatusCode = statusCode };

    public static ObjectResult Invalid(string message) => Fail(400, "invalid_request", message);

    public static ObjectResult NotFound(string message) => Fail(404, "not_found", message);

    public static ObjectResult Unavailable(string message) => Fail(502, "upstream_unavailable", message);
}
