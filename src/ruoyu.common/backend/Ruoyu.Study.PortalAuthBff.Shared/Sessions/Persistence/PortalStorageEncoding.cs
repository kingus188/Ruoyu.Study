using System.Text;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

internal static class PortalStorageEncoding
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static byte[] Encode(string value)
    {
        try
        {
            if (StrictUtf8.GetByteCount(value) is < 1 or > 2048)
                throw new ArgumentException("Invalid Portal metadata length.");
            return StrictUtf8.GetBytes(value);
        }
        catch (EncoderFallbackException)
        {
            throw new ArgumentException("Invalid Portal metadata encoding.");
        }
    }

    public static string Decode(byte[] value)
    {
        try { return StrictUtf8.GetString(value); }
        catch (DecoderFallbackException) { throw new ArgumentException("Invalid stored Portal metadata encoding."); }
    }

    public static DateTime Timestamp(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc || value == DateTime.MinValue || value == DateTime.MaxValue)
            throw new ArgumentException("Portal timestamps must be finite UTC values.");
        return new DateTime(value.Ticks - value.Ticks % 10, DateTimeKind.Utc);
    }
}
