using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

internal sealed class ReadOnlyPortalKeyRepository(string directory) : IXmlRepository
{
    private readonly FileSystemXmlRepository _reader = new(new DirectoryInfo(directory), NullLoggerFactory.Instance);

    public IReadOnlyCollection<XElement> GetAllElements() => _reader.GetAllElements();

    // Also prohibit writes if a future framework path attempts them despite disabled generation.
    public void StoreElement(XElement element, string friendlyName) =>
        throw new InvalidOperationException("Portal key repository is read-only.");
}
