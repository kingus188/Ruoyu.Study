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
