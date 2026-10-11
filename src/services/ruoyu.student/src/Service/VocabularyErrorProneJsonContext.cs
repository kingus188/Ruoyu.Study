using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ruoyu.Study.Student.Service;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(VocabularyErrorProneResponse))]
internal partial class VocabularyErrorProneJsonContext : JsonSerializerContext;
