using System.Collections.Generic;

namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// Configuration for image fingerprint lazy validation.
/// Loaded from "ImageFingerprint" configuration section.
/// </summary>
public class ImageFingerprintOptions
{
    /// <summary>
    /// OSS path prefixes to try when the fingerprint's oss_path no longer exists in OSS.
    /// Lazy validation replaces the current prefix with each candidate prefix and HEAD-checks the result.
    /// Default: ["uploads/", "mistakes/"].
    /// </summary>
    public List<string> OssPrefixes { get; set; } = new() { "uploads/", "mistakes/" };
}
