namespace Ruoyu.Study.Common.StorageReferences;

public sealed record StorageReferencePage(string Version, string Provider, Guid SnapshotId,
    int Index, IReadOnlyList<string> Keys, bool IsLast);
