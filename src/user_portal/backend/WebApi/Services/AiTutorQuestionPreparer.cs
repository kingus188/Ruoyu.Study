using System.Text.Json;
using ImageMagick;
using Ruoyu.Study.Common.Oss;

namespace WebApi.Services;

/// <summary>Pure, bounded image preparation. No learning records or storage objects are written.</summary>
public sealed class AiTutorQuestionPreparer
{
    internal object Prepare(JsonElement root, CancellationToken ct)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2
            || AiTutorJson.String(root, "image") is not { } image || image.Length > AiTutorJson.ChatImageChars
            || !root.TryGetProperty("regions", out var regions) || regions.ValueKind != JsonValueKind.Array || regions.GetArrayLength() is < 1 or > 10)
            throw new ArgumentException("Invalid question preparation request.");
        var comma = image.IndexOf(',');
        if (comma < 0 || image[..comma] is not ("data:image/jpeg;base64" or "data:image/png;base64" or "data:image/webp;base64"))
            throw new ArgumentException("Unsupported question image.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(image[(comma + 1)..]); }
        catch (FormatException) { throw new ArgumentException("Invalid question image."); }
        try
        {
            using var decoded = GuardedImageDecoder.LoadQuestion(bytes);
            var result = new List<object>();
            var total = 0;
            foreach (var region in regions.EnumerateArray())
            {
                ct.ThrowIfCancellationRequested();
                if (region.ValueKind != JsonValueKind.Object || region.EnumerateObject().Count() != 4)
                    throw new ArgumentException("Invalid question region.");
                int Read(string name) => region.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : throw new ArgumentException("Invalid question region.");
                var box = new { x1 = Read("x1"), y1 = Read("y1"), x2 = Read("x2"), y2 = Read("y2") };
                var cropped = decoded.CropQuestion(box.x1, box.y1, box.x2, box.y2);
                if (cropped.Data.Length > 4_400_000 || (total += cropped.Data.Length) > 5_800_000)
                    throw new ArgumentException("Prepared question images exceed the response budget.");
                result.Add(new { box, width = cropped.Width, height = cropped.Height, image = "data:image/jpeg;base64," + Convert.ToBase64String(cropped.Data) });
            }
            ct.ThrowIfCancellationRequested();
            return new { images = result };
        }
        catch (Exception error) when (error is MagickException or InvalidDataException)
        { throw new ArgumentException("Question image could not be decoded."); }
    }
}
