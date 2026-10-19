using System.Net;
using System.Text.Json;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

internal static class IdentitySmsDisabledResponse
{
    public static IdentitySmsFailureReason? Recognize(HttpStatusCode status, JsonElement body)
    {
        if (status != HttpStatusCode.OK || body.ValueKind != JsonValueKind.Object)
            return null;

        // Count case-insensitive aliases too: legacy decoding accepts them, but an
        // ambiguous or differently named field cannot establish this new reason.
        var fields = body.EnumerateObject().Where(p =>
            p.Name.Equals("success", StringComparison.OrdinalIgnoreCase) ||
            p.Name.Equals("message", StringComparison.OrdinalIgnoreCase) ||
            p.Name.Equals("code", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (fields.Length != 3 || fields.Count(p => p.Name == "success") != 1 ||
            fields.Count(p => p.Name == "message") != 1 || fields.Count(p => p.Name == "code") != 1)
            return null;

        return body.GetProperty("success").ValueKind == JsonValueKind.False &&
            body.GetProperty("message").ValueKind == JsonValueKind.String &&
            body.GetProperty("code").ValueKind == JsonValueKind.String &&
            body.GetProperty("code").GetString() == "SMS_LOGIN_DISABLED"
                ? IdentitySmsFailureReason.Disabled : null;
    }
}
