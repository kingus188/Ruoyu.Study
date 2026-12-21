using System.Text.Json.Serialization;

namespace Ruoyu.Study.PortalAuthBff.Shared.Models;

public sealed record IdentityLoginOptions(
    [property: JsonPropertyName("passwordEnabled")] bool PasswordEnabled,
    [property: JsonPropertyName("smsLoginEnabled")] bool SmsLoginEnabled)
{
    [JsonIgnore] public bool BrowserSessionSupported { get; init; }
}
