namespace Ruoyu.Study.Student.Domain.Models;

public sealed record SourceHandoffRequest(Guid SnapshotId, string GroupsDigest, IReadOnlyList<SourceHandoffTarget> Targets);
