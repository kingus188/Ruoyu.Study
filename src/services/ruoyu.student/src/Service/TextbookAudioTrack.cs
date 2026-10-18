using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

public sealed record TextbookAudioTrack(
    [property: JsonRequired] string Id,
    [property: JsonRequired] string BookId,
    [property: JsonRequired] string UnitId,
    [property: JsonRequired] string Title,
    [property: JsonRequired] int DisplayOrder,
    [property: JsonRequired] double DurationSeconds,
    [property: JsonRequired] string Version);
