using Ruoyu.Study.Common.Oss;
using System;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public class PathPrefixValidatorTests
{
    [Fact]
    public void ValidateWritePath_EmptyPrefixesArray_NoValidationPasses()
    {
        var validator = new PathPrefixValidator(Array.Empty<string>());

        // Should not throw for any path
        var exception = Record.Exception(() => validator.ValidateWritePath("uploads/test.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_NullPrefixes_NoValidationPasses()
    {
        var validator = new PathPrefixValidator(null!);

        var exception = Record.Exception(() => validator.ValidateWritePath("uploads/test.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_ValidPrefix_Passes()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        var exception = Record.Exception(() => validator.ValidateWritePath("uploads/test.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_InvalidPrefix_ThrowsUnauthorizedAccessException()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        var ex = Assert.Throws<UnauthorizedAccessException>(
            () => validator.ValidateWritePath("mistakes/test.jpg"));

        Assert.Contains("mistakes/test.jpg", ex.Message);
        Assert.Contains("uploads/", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void ValidateWritePath_EmptyOrWhitespacePath_ThrowsUnauthorizedAccessException(string path)
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        var ex = Assert.Throws<UnauthorizedAccessException>(() => validator.ValidateWritePath(path));
        Assert.Contains("empty", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateWritePath_PathStartsWithSlash_NormalizedBeforeCheck()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        // Leading slash should be stripped, so "/uploads/test.jpg" matches "uploads/"
        var exception = Record.Exception(() => validator.ValidateWritePath("/uploads/test.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_CaseInsensitiveMatching_Passes()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        var exception = Record.Exception(() => validator.ValidateWritePath("Uploads/Test.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_MultipleAllowedPrefixes_ValidPathPasses()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/", "mistakes/", "questions/" });

        Assert.Null(Record.Exception(() => validator.ValidateWritePath("uploads/test.jpg")));
        Assert.Null(Record.Exception(() => validator.ValidateWritePath("mistakes/error.jpg")));
        Assert.Null(Record.Exception(() => validator.ValidateWritePath("questions/q1.jpg")));
    }

    [Fact]
    public void ValidateWritePath_MultipleAllowedPrefixes_InvalidPathThrows()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/", "mistakes/" });

        var ex = Assert.Throws<UnauthorizedAccessException>(
            () => validator.ValidateWritePath("documents/test.jpg"));

        Assert.Contains("documents/test.jpg", ex.Message);
    }

    [Fact]
    public void ValidateWritePath_EmptyPathWithNoPrefixes_Passes()
    {
        // When no prefixes configured, even empty path should pass (no validation at all)
        var validator = new PathPrefixValidator(Array.Empty<string>());

        var exception = Record.Exception(() => validator.ValidateWritePath(""));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_DeepNestedPath_ValidPrefixPasses()
    {
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        var exception = Record.Exception(() => validator.ValidateWritePath("uploads/2025/06/14/abc/image.jpg"));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateWritePath_PartialPrefixMatch_DoesNotPass()
    {
        // "upload/" should not match "uploads/" prefix
        var validator = new PathPrefixValidator(new[] { "uploads/" });

        Assert.Throws<UnauthorizedAccessException>(
            () => validator.ValidateWritePath("upload/test.jpg"));
    }
}
