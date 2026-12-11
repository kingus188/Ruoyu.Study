using System.Reflection;
using System.Text.Json;
using static Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaHttpClient;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

internal static class EmendaWireValidation
{
    internal static void Shape(JsonElement value, Type type)
    {
        if (type == typeof(JsonElement)) return;
        var nullable = Nullable.GetUnderlyingType(type);
        if (nullable != null) { if (value.ValueKind == JsonValueKind.Null) return; type = nullable; }
        if (type == typeof(string)) { RequireValidResponse(value.ValueKind == JsonValueKind.String); return; }
        if (type == typeof(Guid)) { RequireValidResponse(value.ValueKind == JsonValueKind.String && value.TryGetGuid(out _)); return; }
        if (type == typeof(DateTimeOffset)) { RequireValidResponse(value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out _)); return; }
        if (type == typeof(bool)) { RequireValidResponse(value.ValueKind is JsonValueKind.True or JsonValueKind.False); return; }
        if (type.IsPrimitive || type.IsEnum) { RequireValidResponse(value.ValueKind == JsonValueKind.Number); return; }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            RequireValidResponse(value.ValueKind == JsonValueKind.Array);
            foreach (var child in value.EnumerateArray()) Shape(child, type.GenericTypeArguments[0]);
            return;
        }
        RequireValidResponse(value.ValueKind == JsonValueKind.Object);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject()) RequireValidResponse(seen.Add(property.Name));
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // The adapter adds summary counts after reading the authorized summary endpoint.
            if (type == typeof(EmendaJob) && property.Name == nameof(EmendaJob.Summary)) continue;
            if ((type == typeof(EmendaQuestion) || type == typeof(EmendaQuestionView)) && property.Name == nameof(EmendaQuestion.IncludedByRequest) && !value.TryGetProperty("includedByRequest", out _))
                continue;
            if ((type == typeof(RemovalReceipt) || type == typeof(ReviewMistakeItemResult))
                && property.Name is "JobDeleted" or "JobArchived"
                && !value.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name), out _))
                continue;
            // These fields are omitted by upstream compatibility serializers when absent.
            if ((type == typeof(EmendaSource) || type == typeof(EmendaCrop)) && property.Name == "Links"
                || type == typeof(EmendaQuestionView) && property.Name == nameof(EmendaQuestionView.PrimaryImage)
                || type == typeof(MistakeContentImageDto) && property.Name is "DisplayUrl" or "ThumbnailUrl" or "DetailUrl" or "FullscreenUrl" or "OriginalUrl"
                || (type == typeof(EmendaJob) && property.Name is nameof(EmendaJob.Attempt) or nameof(EmendaJob.ReanalysisStatus) or nameof(EmendaJob.ReanalysisScope))
                || property.Name is "QuestionNumber" or "StudentAnswer" or "Orientation" or "ErrorCode"
                || (type == typeof(EmendaQuestion) && property.Name == nameof(EmendaQuestion.Grade))
                || (type == typeof(MistakeItemDto) && property.Name == nameof(MistakeItemDto.SourceExam))
                || (type == typeof(MistakeItemPageResult) && property.Name == nameof(MistakeItemPageResult.ExamId))
                || (type == typeof(MistakeSourceRegionDto) && property.Name == "BoundingBox")
                || (type == typeof(ReviewMistakeItemResult) && property.Name is "OperationId" or "ReturnState" or "ConfirmedRecordId" or "ErrorKind"))
            {
                if (!value.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name), out var optional) || optional.ValueKind == JsonValueKind.Null) continue;
            }
            // mistake-http-v9 content members are always present but may be null.
            if (type == typeof(MistakeContentDto) && property.Name is "Statement" or "StudentAnswer" or "ReferenceAnswer" or "Explanation" or "Evidence"
                || type == typeof(MistakeExamSource) && property.Name == nameof(MistakeExamSource.Title)
                || type == typeof(MistakeContentImageDto) && property.Name == "Box")
            {
                RequireValidResponse(value.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name), out var member));
                if (member.ValueKind == JsonValueKind.Null) continue;
            }
            RequireValidResponse(value.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name), out var field));
            Shape(field, property.PropertyType);
        }
    }

    internal static void Job(EmendaJob job)
    {
        RequireValidResponse(job.Id != Guid.Empty && !string.IsNullOrWhiteSpace(job.StudentId) && job.StudentId.Length <= 36
            && !job.StudentId.Any(char.IsControl) && job.Grade is >= 0 and <= 12
            && job.Status is "Staging" or "AwaitingStart" or "Queued" or "Running" or "Succeeded" or "Failed"
            && job.ReanalysisScope is null or "upload" or "question"
            && (job.ReanalysisStatus is null || job.Status == "Succeeded" && job.ReanalysisStatus is "Queued" or "Running" or "Succeeded" or "Failed")
            && job.Version >= 0 && job.CreatedAt != default && job.UpdatedAt >= job.CreatedAt
            && job.Sources.Count is >= 1 and <= 60 && job.Sources.Select(s => s.Id).Distinct().Count() == job.Sources.Count);
        foreach (var source in job.Sources)
        {
            RequireValidResponse(source.Id != Guid.Empty && !string.IsNullOrWhiteSpace(source.Path) && source.ContentType is "image/png" or "image/jpeg"
                && source.Length is > 0 and <= 15 * 1024 * 1024 && Digest(source.Sha256)
                && source.Width is > 0 and <= 8192 && source.Height is > 0 and <= 8192
                && (long)source.Width * source.Height <= 16_000_000 && (source.Orientation == null || source.Orientation is >= 1 and <= 8));
        }
        Questions(job.Questions);
        var sources = job.Sources.Select(s => s.Id).ToHashSet();
        foreach (var view in job.Questions) foreach (var region in view.Question.Regions) RequireValidResponse(sources.Contains(region.SourceId));
        RequireValidResponse(job.Version > 0 || job.Questions.Count == 0);
        RequireValidResponse(job.Status != "Succeeded" || job.Version > 0);
    }

    internal static void Questions(List<EmendaQuestionView> questions)
    {
        RequireValidResponse(questions.Select(v => v.Question.Id).Distinct().Count() == questions.Count);
        foreach (var view in questions)
        {
            var q = view.Question;
            var hasQuestionImage = view.PrimaryImage is not null || view.Images.Count > 0;
            RequireValidResponse(q.Id != Guid.Empty && q.Subject is >= 1 and <= 9 && (q.Grade is null or (>= 1 and <= 12)) && Text(q.Statement, 8000, true)
                && (q.QuestionNumber == null || Text(q.QuestionNumber, 64, true) && q.QuestionNumber.Trim() == q.QuestionNumber && !q.QuestionNumber.Any(char.IsControl))
                && (q.StudentAnswer == null || Text(q.StudentAnswer, 8000)) && Text(q.ReferenceAnswer, 16000)
                && Text(q.Explanation, 16000) && Text(q.Evidence, 16000) && q.Outcome is "correct" or "incorrect" or "unknown"
                && q.Regions.Count is >= 1 and <= 32
                && (view.Images.Count == 0 || view.Images.Count == q.Regions.Count)
                && (q.Outcome != "incorrect" || hasQuestionImage)
                && (view.ItemId == null || view.ItemId != Guid.Empty));
            if (view.PrimaryImage is { } primary)
                RequireValidResponse(view.ItemId.HasValue && !view.ItemDeleted &&
                    !string.IsNullOrWhiteSpace(primary.Path) && primary.Length is > 0 and <= 64 * 1024 * 1024 &&
                    primary.Width is > 0 and <= 8192 && primary.Height is > 0 and <= 8192 &&
                    (long)primary.Width * primary.Height <= 16_000_000 && Digest(primary.Sha256));
            if (view.IncludedByRequest && !view.ItemDeleted) RequireValidResponse(view.ItemId.HasValue && hasQuestionImage);
            if (q.Outcome != "unknown") RequireValidResponse(!string.IsNullOrWhiteSpace(q.StudentAnswer) && !string.IsNullOrWhiteSpace(q.ReferenceAnswer) && !string.IsNullOrWhiteSpace(q.Evidence));
            for (var index = 0; index < q.Regions.Count; index++)
            {
                var region = q.Regions[index];
                RequireValidResponse(region.SourceId != Guid.Empty && double.IsFinite(region.X0) && double.IsFinite(region.X1)
                    && double.IsFinite(region.Y0) && double.IsFinite(region.Y1) && region.X0 >= 0 && region.X0 < region.X1
                    && region.X1 <= 1 && region.Y0 >= 0 && region.Y0 < region.Y1 && region.Y1 <= 1);
                if (view.Images.Count == 0) continue;
                var crop = view.Images[index];
                RequireValidResponse(crop.SourceId == region.SourceId && crop.Region == region && !string.IsNullOrWhiteSpace(crop.Path)
                    && crop.Width is > 0 and <= 8192 && crop.Height is > 0 and <= 8192
                    && (long)crop.Width * crop.Height <= 16_000_000 && crop.Length is > 0 and <= 64 * 1024 * 1024 && Digest(crop.Sha256));
            }
        }
    }

    private static bool Text(string? value, int max, bool required = false) => value != null && value.Length <= max && (!required || !string.IsNullOrWhiteSpace(value));
    private static bool Digest(string? value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
