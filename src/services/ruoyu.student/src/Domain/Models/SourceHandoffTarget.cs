namespace Ruoyu.Study.Student.Domain.Models;

public sealed record SourceHandoffTarget(string SourcePath, string TargetKey, long Length, string Sha256);
