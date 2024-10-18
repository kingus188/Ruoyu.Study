using QRCoder;

namespace Ruoyu.Infrastructure.Study.Tools;

public static class QrGenerator
{
    public static byte[] Create(string value)
    {
        using var qrCodeGenerator = new QRCodeGenerator();
        using var qrCodeData = qrCodeGenerator.CreateQrCode(value, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new BitmapByteQRCode(qrCodeData);
        var bitmap = qrCode.GetGraphic(8);
        return bitmap;
    }
}