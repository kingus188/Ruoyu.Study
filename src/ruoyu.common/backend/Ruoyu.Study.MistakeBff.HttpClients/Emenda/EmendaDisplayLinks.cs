namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

/// <summary>Rebind Emenda's image choices to the same authorized resource in the Portal.</summary>
public record EmendaDisplayLinks(string DisplayUrl, string ThumbnailUrl, string DetailUrl, string FullscreenUrl, string OriginalUrl)
{
    public static EmendaDisplayLinks ForPortal(EmendaDisplayLinks? upstream, string resource, Func<string, string> local, bool list)
    {
        // Older v11 responses omit all five fields. Keep this rollout fallback inside the BFF.
        if (upstream is null)
            return new(local(list ? "thumbnail" : "small"), local("thumbnail"), local("small"), local("medium"), local("full"));

        string Preview(string url)
        {
            foreach (var size in new[] { "thumbnail", "small", "medium" })
                if (url == resource + "?size=" + size) return local(size);
            throw new EmendaFailureException(502, "EMENDA_INVALID_RESPONSE");
        }
        EmendaHttpClient.RequireValidResponse(upstream.OriginalUrl == resource || upstream.OriginalUrl == resource + "?size=full");
        return new(Preview(upstream.DisplayUrl), Preview(upstream.ThumbnailUrl), Preview(upstream.DetailUrl),
            Preview(upstream.FullscreenUrl), local("full"));
    }
}
