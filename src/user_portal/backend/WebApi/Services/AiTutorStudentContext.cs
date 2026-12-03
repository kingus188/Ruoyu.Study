using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Services;

/// <summary>Only server-resolved student fields may cross the Agent boundary.</summary>
internal static class AiTutorStudentContext
{
    internal static string? RequestedId(HttpContext context)
        => context.Request.Query.TryGetValue("studentId", out var values) && values.Count == 1
            && !string.IsNullOrWhiteSpace(values[0]) ? values[0] : null;

    internal static string Owner(StudentInfo student)
        => "ruoyu:student:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(student.Id.ToLowerInvariant())));

    internal static byte[]? Add(byte[] body, StudentInfo student)
    {
        var fields = new Dictionary<string, object>();
        if (GradeConstants.IsValid(student.Grade))
        {
            fields["grade"] = student.Grade;
            fields["gradeName"] = GradeConstants.GetFullDisplayName(student.Grade);
        }
        if (!string.IsNullOrWhiteSpace(student.Name) && AiTutorJson.CodePoints(student.Name) <= 100)
            fields["displayName"] = student.Name;
        var context = JsonSerializer.SerializeToUtf8Bytes(fields);
        var marker = body.Length == 2 ? "\"studentContext\":"u8 : ",\"studentContext\":"u8;
        if (body.Length + marker.Length + context.Length > AiTutorJson.ChatBytes) return null;
        var result = new byte[body.Length + marker.Length + context.Length];
        body.AsSpan(0, body.Length - 1).CopyTo(result);
        marker.CopyTo(result.AsSpan(body.Length - 1));
        context.CopyTo(result.AsSpan(body.Length - 1 + marker.Length));
        result[^1] = (byte)'}';
        return result;
    }
}
