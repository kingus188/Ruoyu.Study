using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

public sealed record McpMembershipRequest(string UserId, string? Phone, long Timestamp)
{
    public const string Header = "X-Mcp-Membership";

    private byte[] Signature(string key) => HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),
        Encoding.UTF8.GetBytes("ruoyu/mcp/membership/v1:" + JsonSerializer.Serialize(this)));

    public string Sign(string key) => Convert.ToHexString(Signature(key));

    public bool IsValid(string? key, string signature)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (string.IsNullOrWhiteSpace(UserId) || string.IsNullOrWhiteSpace(key)
            || Timestamp < now - 60 || Timestamp > now + 60) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(signature), Encoding.ASCII.GetBytes(Sign(key)));
    }
}
