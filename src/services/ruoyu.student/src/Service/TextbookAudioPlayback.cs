using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

public sealed record TextbookAudioPlayback(
    [property: JsonRequired] string TrackId,
    [property: JsonRequired] string Url,
    [property: JsonRequired, JsonConverter(typeof(AudioExpiryConverter))] DateTimeOffset ExpiresAt);
