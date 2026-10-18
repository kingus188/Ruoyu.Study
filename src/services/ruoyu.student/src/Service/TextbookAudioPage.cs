using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

public sealed record TextbookAudioPage(
    [property: JsonRequired] IReadOnlyList<TextbookAudioTrack> Items,
    [property: JsonRequired] int TotalCount,
    [property: JsonRequired] int TotalPage);
