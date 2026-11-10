using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(VocabularyWordListResponse))]
internal partial class VocabularyWordListJsonContext : JsonSerializerContext;
