using System;
using System.Collections.Generic;

namespace Ruoyu.Study.Student.Domain.Models;

public class ImageUploadRecordModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string? Comments { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
