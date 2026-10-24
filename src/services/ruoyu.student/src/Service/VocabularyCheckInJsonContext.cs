using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(VocabularyCheckInResponse))]
internal partial class VocabularyCheckInJsonContext : JsonSerializerContext;
