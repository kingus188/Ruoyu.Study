using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>Checks independent source-space evidence before any figure pixels may be returned.</summary>
internal static class WorksheetFigureEvidence
{
    private const int MaxRegions = 8;
    private const int MaxLabels = 128;
    private const int MaxLabelLength = 80;

    internal readonly record struct Bounds(int Left, int Top, int Right, int Bottom)
    {
        internal bool Contains(Bounds other) => Left <= other.Left && Top <= other.Top
            && Right >= other.Right && Bottom >= other.Bottom;

        internal bool Overlaps(Bounds other) => Left < other.Right && Right > other.Left
            && Top < other.Bottom && Bottom > other.Top;

        internal Bounds Include(Bounds other) => new(Math.Min(Left, other.Left), Math.Min(Top, other.Top),
            Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
    }

    internal readonly record struct Label(string Text, Bounds Bounds);
    internal readonly record struct Region(Bounds Bounds, Label[] Labels);

    internal static Region[] ReadLocator(JsonElement root, int width, int height)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2
            || !root.TryGetProperty("status", out var status) || !root.TryGetProperty("regions", out var items)
            || items.ValueKind != JsonValueKind.Array)
            throw new WorksheetPrintImageClient.Failure(502, "invalid_locator_response");
        var count = items.GetArrayLength();
        if (Is(status, "none") && count == 0) return [];
        if (Is(status, "uncertain") && count == 0) throw new WorksheetPrintImageClient.Failure(422, "locator_uncertain");
        if (!Is(status, "figures") || count == 0)
            throw new WorksheetPrintImageClient.Failure(502, "invalid_locator_response");

        var regions = ReadRegions(items, width, height, "invalid_locator_response");
        long area = 0;
        for (var i = 0; i < regions.Length; i++)
        {
            var bounds = regions[i].Bounds;
            // Model boxes estimate glyph extents; give labels half their measured height of clearance
            // before reviewing the actual crop. Never enlarge a crop after it has been reviewed.
            foreach (var label in regions[i].Labels)
            {
                var box = label.Bounds;
                var clearance = (box.Bottom - box.Top + 1) / 2;
                bounds = bounds.Include(new Bounds(Math.Max(0, box.Left - clearance), Math.Max(0, box.Top - clearance),
                    Math.Min(width, box.Right + clearance), Math.Min(height, box.Bottom + clearance)));
            }
            regions[i] = regions[i] with { Bounds = bounds };
            for (var j = 0; j < i; j++)
                if (bounds.Overlaps(regions[j].Bounds)) throw new WorksheetPrintImageClient.Failure(422, "unsafe_overlap");
            area += (long)(bounds.Right - bounds.Left) * (bounds.Bottom - bounds.Top);
        }
        if (area == (long)width * height) throw new WorksheetPrintImageClient.Failure(422, "unsafe_whole_source");
        return regions;
    }

    internal static void VerifyReview(JsonElement root, Region[] proposed, int width, int height)
    {
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 3
            || !root.TryGetProperty("status", out var status) || !root.TryGetProperty("reason", out var reason)
            || !root.TryGetProperty("regions", out var items) || items.ValueKind != JsonValueKind.Array
            || reason.ValueKind != JsonValueKind.String)
            throw new WorksheetPrintImageClient.Failure(502, "invalid_review_response");
        // Only fixed categories may escape to the BFF's existing reason logger; never model prose or labels.
        if (Is(status, "uncertain"))
            throw reason.GetString() switch
            {
                "missing_content" => new WorksheetPrintImageClient.Failure(422, "review_missing_content"),
                "clipped_content" => new WorksheetPrintImageClient.Failure(422, "review_clipped_content"),
                "unwanted_content" => new WorksheetPrintImageClient.Failure(422, "review_unwanted_content"),
                "unreadable" => new WorksheetPrintImageClient.Failure(422, "review_unreadable"),
                "uncertain" => new WorksheetPrintImageClient.Failure(422, "review_uncertain"),
                _ => new WorksheetPrintImageClient.Failure(502, "invalid_review_response"),
            };
        if (!Is(status, "verified") || !Is(reason, "none"))
            throw new WorksheetPrintImageClient.Failure(502, "invalid_review_response");

        var reviewed = ReadRegions(items, width, height, "invalid_review_response");
        if (reviewed.Length != proposed.Length) throw new WorksheetPrintImageClient.Failure(422, "review_figure_mismatch");
        for (var i = 0; i < proposed.Length; i++)
        {
            var crop = proposed[i].Bounds;
            if (!crop.Contains(reviewed[i].Bounds)
                || reviewed[i].Labels.Any(label => !crop.Contains(label.Bounds)))
                throw new WorksheetPrintImageClient.Failure(422, "review_evidence_outside_crop");
            // Independent review must actually account for every located label, including repeated text at different points.
            if (proposed[i].Labels.Length == 0) continue;
            var matches = new int[reviewed[i].Labels.Length];
            Array.Fill(matches, -1);
            var visited = new bool[matches.Length];
            for (var label = 0; label < proposed[i].Labels.Length; label++)
            {
                Array.Clear(visited);
                if (!MatchLabel(label, proposed[i].Labels, reviewed[i].Labels, matches, visited))
                    throw new WorksheetPrintImageClient.Failure(422, "review_missing_label");
            }
        }
    }

    private static bool MatchLabel(int index, Label[] located, Label[] reviewed, int[] matches, bool[] visited)
    {
        for (var i = 0; i < reviewed.Length; i++)
        {
            if (visited[i] || located[index].Text != reviewed[i].Text
                || !located[index].Bounds.Overlaps(reviewed[i].Bounds)) continue;
            visited[i] = true;
            // Reassign an earlier ambiguous match instead of rejecting a valid one-to-one pairing.
            if (matches[i] >= 0 && !MatchLabel(matches[i], located, reviewed, matches, visited)) continue;
            matches[i] = index;
            return true;
        }
        return false;
    }

    private static Region[] ReadRegions(JsonElement items, int width, int height, string invalidResponse)
    {
        if (items.GetArrayLength() > MaxRegions) throw new WorksheetPrintImageClient.Failure(502, invalidResponse);
        var regions = new Region[items.GetArrayLength()];
        var totalLabels = 0;
        for (var i = 0; i < regions.Length; i++)
        {
            var item = items[i];
            if (item.ValueKind != JsonValueKind.Object || item.EnumerateObject().Count() != 2
                || !item.TryGetProperty("bounds", out var bounds) || !item.TryGetProperty("labels", out var labels)
                || labels.ValueKind != JsonValueKind.Array)
                throw new WorksheetPrintImageClient.Failure(502, invalidResponse);
            totalLabels += labels.GetArrayLength();
            if (totalLabels > MaxLabels) throw new WorksheetPrintImageClient.Failure(502, invalidResponse);
            var parsed = new Label[labels.GetArrayLength()];
            for (var j = 0; j < parsed.Length; j++)
            {
                var label = labels[j];
                if (label.ValueKind != JsonValueKind.Object || label.EnumerateObject().Count() != 2
                    || !label.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String
                    || !label.TryGetProperty("bounds", out var labelBounds))
                    throw new WorksheetPrintImageClient.Failure(502, invalidResponse);
                var value = text.GetString()!;
                if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLabelLength)
                    throw new WorksheetPrintImageClient.Failure(502, invalidResponse);
                parsed[j] = new Label(value, ReadBounds(labelBounds, width, height));
            }
            regions[i] = new Region(ReadBounds(bounds, width, height), parsed);
        }
        return regions;
    }

    private static Bounds ReadBounds(JsonElement value, int width, int height)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 4
            || !Coordinate(value[0], out var left) || !Coordinate(value[1], out var top)
            || !Coordinate(value[2], out var right) || !Coordinate(value[3], out var bottom)
            || left >= right || top >= bottom || right > width || bottom > height)
            throw new WorksheetPrintImageClient.Failure(502, "invalid_coordinates");
        return new Bounds(left, top, right, bottom);
    }

    private static bool Coordinate(JsonElement value, out int coordinate)
    {
        coordinate = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out coordinate) && coordinate >= 0;
    }

    private static bool Is(JsonElement value, string expected) => value.ValueKind == JsonValueKind.String && value.ValueEquals(expected);
}
