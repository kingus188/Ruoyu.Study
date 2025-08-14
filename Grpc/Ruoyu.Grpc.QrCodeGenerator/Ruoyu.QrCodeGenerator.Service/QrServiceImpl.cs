using Google.Protobuf;
using Grpc.Core;
using Ruoyu.QrGenerator.Contract.Protos;
using SkiaSharp;
using System;
using System.IO;
using System.Threading.Tasks;
using ZXing;
using ZXing.Common;
using ZXing.SkiaSharp;
using ZXing.SkiaSharp.Rendering;

namespace Ruoyu.QrCodeGenerator.Service;

public class QrServiceImpl : QrService.QrServiceBase
{
    private const int MaxSize = 2000;
    private const int DefaultSize = 100;
    private const int MaxDataLen = 2953; // QR Version 40 二进制上限（容错级别 M）

    public override async Task<BytesResponse> GenerateQr(GenerateQrRequest request, ServerCallContext context)
    {
        // 1. 非空/空白
        if (string.IsNullOrWhiteSpace(request.Data))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Data cannot be null or empty"));

        // 2. 长度限制（UTF-8 字节）
        if (System.Text.Encoding.UTF8.GetByteCount(request.Data) > MaxDataLen)
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Data too long, max {MaxDataLen} bytes"));

        // 3. 宽高范围
        var w = Math.Clamp(request.Width > 0 ? request.Width : DefaultSize, 1, MaxSize);
        var h = Math.Clamp(request.Height > 0 ? request.Height : DefaultSize, 1, MaxSize);

        return await Task.Run(() =>
        {
            var writer = new BarcodeWriter
            {
                Format = BarcodeFormat.QR_CODE,
                Options = new EncodingOptions
                {
                    Width = w,
                    Height = h,
                    Margin = 1
                },
                Renderer = new SKBitmapRenderer()
            };

            using var bitmap = writer.Write(request.Data);
            using var ms = new MemoryStream();
            using var surface = SKSurface.Create(new SKImageInfo(bitmap.Width, bitmap.Height));
            surface.Canvas.DrawBitmap(bitmap, 0, 0);
            using var img = surface.Snapshot();
            using var png = img.Encode(SKEncodedImageFormat.Png, 100);
            png.SaveTo(ms);

            return new BytesResponse { Bytes = ByteString.CopyFrom(ms.ToArray()) };
        });
    }
}