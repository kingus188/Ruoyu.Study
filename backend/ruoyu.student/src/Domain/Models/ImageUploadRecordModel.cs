using System;
using System.Collections.Generic;

namespace Ruoyu.Study.Student.Domain.Models;

public class ImageUploadRecordModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public int Classification { get; set; }
    public int Subject { get; set; }
    public int Grade { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string? Comments { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public int Version { get; set; }
    public List<int> ImageRotations { get; set; } = new();
}
