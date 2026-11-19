using System.Net;
using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

/// <summary>Open each buffered form section only when multipart serialization reaches it.
/// Form files can share a single seekable request stream.</summary>
internal sealed class EmendaFormFileContent(IFormFile file) : HttpContent
{
    protected override bool TryComputeLength(out long length)
    {
        length = file.Length;
        return true;
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) =>
        file.CopyToAsync(stream, cancellationToken);
}
