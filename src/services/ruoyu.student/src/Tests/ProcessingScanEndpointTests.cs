using System.Reflection;
using Microsoft.AspNetCore.Http;
using Moq;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class ProcessingScanEndpointTests
{
    [Fact]
    public async Task SuccessReturnsEnvelopeWithMappedSourceFields()
    {
        var now = DateTimeOffset.UtcNow;
        var records = new Mock<IImageUploadRecordRepository>(MockBehavior.Strict);
        records.Setup(r => r.GetDatabaseTimeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(now);
        records.Setup(r => r.ScanProcessingAsync(now, null, null, 51, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ImageUploadRecordModel>
            {
                new() { Id = Guid.NewGuid(), StudentId = "student-1", CreatedAt = now.AddDays(-1),
                    ImagePaths = new() { new() { Path = "uploads/a", Type = "mistake" } } }
            });

        var result = await InvokeAsync(null, 50, new ProcessingUploadScanService(records.Object));
        Assert.Equal(200, ((IStatusCodeHttpResult)result).StatusCode);
        var envelope = ((IValueHttpResult)result).Value!;
        var page = (ProcessingUploadScanResult)envelope.GetType().GetProperty("data")!.GetValue(envelope)!;
        Assert.False(page.HasMore);
        var record = Assert.Single(page.Items);
        Assert.Equal("student-1", record.StudentId);
        Assert.Equal("uploads/a", Assert.Single(record.ImageEntries).Path);
        records.VerifyAll();
    }

    [Theory]
    [InlineData("invalid", 50)]
    [InlineData(null, 101)]
    public async Task InvalidInputReturns400WithoutSchemaData(string? cursor, int size)
    {
        var records = new Mock<IImageUploadRecordRepository>();
        records.Setup(r => r.GetDatabaseTimeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(DateTimeOffset.UtcNow);
        var result = await InvokeAsync(cursor, size, new ProcessingUploadScanService(records.Object));
        Assert.Equal(400, ((IStatusCodeHttpResult)result).StatusCode);
        records.Verify(r => r.ScanProcessingAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(),
            It.IsAny<Guid?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExpiredCursorReturns400WithoutQueryingRows()
    {
        var old = DateTimeOffset.UtcNow.AddDays(-2);
        var raw = $"1|{old.UtcTicks}|{old.UtcTicks}|{Guid.NewGuid():N}";
        var cursor = Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(raw))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var records = new Mock<IImageUploadRecordRepository>();
        records.Setup(r => r.GetDatabaseTimeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(DateTimeOffset.UtcNow);
        var result = await InvokeAsync(cursor, 50, new ProcessingUploadScanService(records.Object));
        Assert.Equal(400, ((IStatusCodeHttpResult)result).StatusCode);
        records.Verify(r => r.ScanProcessingAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(),
            It.IsAny<Guid?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Task<IResult> InvokeAsync(string? cursor, int pageSize, ProcessingUploadScanService service)
    {
        var handler = typeof(ImageUploadHttpEndpoints).GetMethod("ScanProcessingUploadRecords",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Task<IResult>)handler.Invoke(null, new object?[] { cursor, pageSize, service, CancellationToken.None })!;
    }
}
