using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class ReturnedReceiptTests : TestBase
{
    [Theory]
    [InlineData("digest-empty")]
    [InlineData("digest-short")]
    [InlineData("digest-uppercase")]
    [InlineData("digest-invalid")]
    [InlineData("student-empty")]
    [InlineData("student-long")]
    [InlineData("record-empty")]
    [InlineData("time-min")]
    [InlineData("time-max")]
    [InlineData("operation-mismatch")]
    public async Task IncompleteStoredRowCannotBecomeSuccessfulReceiptAsync(string variant)
    {
        var row = ValidRow();
        switch (variant)
        {
            case "digest-empty": row.PayloadDigest = ""; break;
            case "digest-short": row.PayloadDigest = "abc"; break;
            case "digest-uppercase": row.PayloadDigest = new string('A', 64); break;
            case "digest-invalid": row.PayloadDigest = new string('g', 64); break;
            case "student-empty": row.StudentId = " "; break;
            case "student-long": row.StudentId = new string('s', 37); break;
            case "record-empty": row.UploadRecordId = Guid.Empty; break;
            case "time-min": row.CreatedAt = DateTimeOffset.MinValue; break;
            case "time-max": row.CreatedAt = DateTimeOffset.MaxValue; break;
            case "operation-mismatch": row.OperationId = "other"; break;
        }
        var operations = new Mock<IReturnedRecordOperationRepository>(MockBehavior.Strict);
        operations.Setup(repo => repo.GetByOperationIdAsync("receipt-op", It.IsAny<CancellationToken>())).ReturnsAsync(row);
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadOnlyDomain(operations).GetReturnedReceiptAsync("receipt-op", default));
        operations.Verify(repo => repo.GetByOperationIdAsync("receipt-op", It.IsAny<CancellationToken>()), Times.Once);
        operations.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReceiptUsesOnlyStoredOperationAndCancellationIsNeverNotFoundAsync()
    {
        var operations = new Mock<IReturnedRecordOperationRepository>(MockBehavior.Strict);
        var row = ValidRow();
        operations.Setup(repo => repo.GetByOperationIdAsync("receipt-op", It.IsAny<CancellationToken>())).ReturnsAsync(row);
        var service = ReadOnlyDomain(operations);
        Assert.Same(row, await service.GetReturnedReceiptAsync("receipt-op", default));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetReturnedReceiptAsync("receipt-op", cancellation.Token));
        operations.Verify(repo => repo.GetByOperationIdAsync("receipt-op", It.IsAny<CancellationToken>()), Times.Once);
        operations.Setup(repo => repo.GetByOperationIdAsync("receipt-op", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetReturnedReceiptAsync("receipt-op", default));
    }

    [Theory]
    [InlineData(false, "407a1f76d8e7719465e2149ae854c71fabbbea3da62ffacede9cde2356cdf80c")]
    [InlineData(true, "141ae46614cbe29dcd08b781eb417f749ab49822e12d7faa3f387ae14f919153")]
    public async Task OriginalPostPersistsFixedV1VectorWithoutChangingOrderOrUnicodeAsync(bool unicode, string expected)
    {
        _mockOssService.Setup(oss => oss.DownloadAsync(It.IsAny<string>())).ReturnsAsync((string _) => new MemoryStream([1, 2, 3]));
        var service = new ImageUploadDomainService(_imageUploadRecordRepository, _imageFingerprintRepository,
            _removalTombstoneRepository, _returnedRecordOperationRepository, _unitOfWork, _mockOssService.Object,
            _uploadAnalysisQueue, _mockImageUploadLogger.Object, new TestSourceObjectProtection());
        var entries = unicode ? UnicodeEntries() : new List<ImagePathEntry> { new() { Path = "uploads/A", Type = "mistake" } };
        var student = unicode ? "学😀" : "s";
        var comments = unicode ? "备注:|😀" : "";
        var reason = unicode ? "退回中文|:" : null;
        var result = await service.CreateReturnedRecordAsync(student, entries, comments, reason, "vector");
        Assert.Equal(ReturnedRecordOperationOutcome.Created, result.Outcome);
        Assert.Equal(expected, (await _dbContext.ReturnedRecordOperations.SingleAsync()).PayloadDigest);
        Assert.Equal(expected, (await service.GetReturnedReceiptAsync("vector", default))!.PayloadDigest);
        if (unicode)
        {
            var reordered = entries.AsEnumerable().Reverse().ToList();
            // The palindrome still keeps duplicates; swapping the first two changes the payload.
            (reordered[0], reordered[1]) = (reordered[1], reordered[0]);
            Assert.Equal(ReturnedRecordOperationOutcome.Conflict,
                (await service.CreateReturnedRecordAsync(student, reordered, comments, reason, "vector")).Outcome);
            var changedCase = UnicodeEntries(); changedCase[0].Type = "mistake";
            Assert.Equal(ReturnedRecordOperationOutcome.Conflict,
                (await service.CreateReturnedRecordAsync(student, changedCase, comments, reason, "vector")).Outcome);
        }
        Assert.Single(await _dbContext.ReturnedRecordOperations.ToListAsync());
    }

    internal static List<ImagePathEntry> UnicodeEntries() =>
    [
        new() { Path = "uploads/猫😀:|.jpg", Type = "MiStAkE" },
        new() { Path = "uploads/a.jpg", Type = "mistake" },
        new() { Path = "uploads/猫😀:|.jpg", Type = "MiStAkE" }
    ];

    [Fact]
    public void ExistingCanonicalEncodingRetainsIsolatedSurrogateReplacement()
    {
        var method = typeof(ImageUploadDomainService).GetMethod("ComputeReturnedPayloadDigest",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var digest = method.Invoke(null, ["s", new List<ImagePathEntry> { new() { Path = "uploads/A", Type = "mistake" } }, "\ud800", null]);
        Assert.Equal("b82c325487182760bceca06efee0ebdb6532f612b391b46e6c228491f3f03684", digest);
    }

    private static ReturnedRecordOperationModel ValidRow() => new()
    { OperationId = "receipt-op", StudentId = "student-a", PayloadDigest = new string('a', 64), UploadRecordId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };

    private static ImageUploadDomainService ReadOnlyDomain(Mock<IReturnedRecordOperationRepository> operations) => new(
        new Mock<IImageUploadRecordRepository>(MockBehavior.Strict).Object,
        new Mock<IImageFingerprintRepository>(MockBehavior.Strict).Object,
        new Mock<IUploadRecordRemovalTombstoneRepository>(MockBehavior.Strict).Object, operations.Object,
        new Mock<IUnitOfWork>(MockBehavior.Strict).Object, new Mock<IOssService>(MockBehavior.Strict).Object,
        new Mock<IUploadAnalysisQueue>(MockBehavior.Strict).Object, NullLogger<ImageUploadDomainService>.Instance,
        new Mock<ISourceObjectProtection>(MockBehavior.Strict).Object);
}
