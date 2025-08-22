using Google.Protobuf;
using Qz.GrpcImage.Contract.Protos;

namespace Ruoyu.App.Study.Service.Common;

public static class ThumbnailImage
{
    private const int _05M = _1M / 2;
    private const int _1M = 1 * 1024 * 1024;
    private const int _2M = 2 * _1M;

    public static byte[] Compress05M360(byte[] imageData, ImageService.ImageServiceClient imageService)
    {
        return imageService.Compress(new CompressRequest
        {
            Image = ByteString.CopyFrom(imageData),
            MaxSide = 360,
            MaxBytes = _05M
        }).Value.ToByteArray();
    }

    public static byte[] Compress1M720(byte[] imageData, ImageService.ImageServiceClient imageService)
    {
        return imageService.Compress(new CompressRequest
        {
            Image = ByteString.CopyFrom(imageData),
            MaxSide = 720,
            MaxBytes = _2M
        }).Value.ToByteArray();
    }

    public static byte[] Compress2M1280(byte[] imageData, ImageService.ImageServiceClient imageService)
    {
        return imageService.Compress(new CompressRequest
        {
            Image = ByteString.CopyFrom(imageData),
            MaxSide = 1280,
            MaxBytes = _2M
        }).Value.ToByteArray();
    }
}