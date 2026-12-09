using System.Text.Json;
using System.Text.Json.Serialization;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace WebApi.Models;

// Applied to Portal responses after the HTTP client has validated and rebound the image links.
internal sealed class EmendaQuestionResponseConverter : JsonConverter<EmendaQuestionView>
{
    public override void Write(Utf8JsonWriter writer, EmendaQuestionView view, JsonSerializerOptions options)
    {
        IReadOnlyList<object> images = view.PrimaryImage is { } primary ? [primary] : view.Images;
        JsonSerializer.Serialize(writer, new { view.Question, view.ItemId, view.ItemDeleted, view.IncludedByRequest, Images = images }, options);
    }

    public override EmendaQuestionView Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        throw new NotSupportedException("Extraction questions are output-only in the Portal API.");
}
