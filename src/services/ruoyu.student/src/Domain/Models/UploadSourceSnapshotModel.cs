namespace Ruoyu.Study.Student.Domain.Models;

public sealed record UploadSourceSnapshotModel(Guid SnapshotId, Guid SourceUploadId, string StudentId,
    Guid ContentRevision, DateTimeOffset AcquiredAt, string AcquiredBy,
    IReadOnlyList<SourceSnapshotImage> Images, IReadOnlyList<int> ImageRotations);
