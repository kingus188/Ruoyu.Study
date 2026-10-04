namespace Ruoyu.Study.Common.StorageReferences;

public sealed record StorageReferenceMetadata(string Version, string Provider, Guid SnapshotId,
    DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, string Coverage, int EntryCount,
    int PageSize, int PageCount, string Sha256, bool DeletionAuthorized);
