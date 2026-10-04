using System.Text.Json;
using Ruoyu.Study.Common.StorageReferences;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public sealed class StorageReferenceContractTests
{
    [Fact]
    public void Digest_MatchesIndependentUtf8LengthPrefixVectors()
    {
        Assert.Equal("ff2e208171ab927e23e3894adebb96edf084018383fe07a2b09ceed466d93486", StorageReferenceContract.Digest("student", []));
        var keys = StorageReferenceContract.CanonicalKeys(["uploads/😀.jpg", "uploads/中.jpg", "uploads/a.jpg", "uploads/A.jpg", "uploads/\uE000.jpg", "uploads/a.jpg"]);
        Assert.Equal(new[] { "uploads/A.jpg", "uploads/a.jpg", "uploads/中.jpg", "uploads/\uE000.jpg", "uploads/😀.jpg" }, keys);
        Assert.Equal("a19c6f14588e50a132f97232022a34a0243eb9e441f96fbe0e26863a4a4628f0", StorageReferenceContract.Digest("student", keys));
    }

    [Fact]
    public void Limits_RejectExcessEntriesAndBytesAndInvalidSurrogates()
    {
        var maximum = Enumerable.Range(0, 100000).Select(index => $"uploads/{index:D6}").ToArray();
        Assert.Equal(100000, StorageReferenceContract.CanonicalKeys(maximum).Length);
        Assert.Throws<InvalidOperationException>(() => StorageReferenceContract.CanonicalKeys(maximum.Append("uploads/extra")));
        Assert.Throws<InvalidOperationException>(() => StorageReferenceContract.CanonicalKeys([new string('x', StorageReferenceContract.MaximumBytes)]));
        Assert.Throws<System.Text.EncoderFallbackException>(() => StorageReferenceContract.CanonicalKeys(["uploads/\uD800"]));
    }

    [Theory]
    [InlineData("paths", "[null]")]
    [InlineData("regions", "[{\"sourceImagePath\":\"\"}]")]
    [InlineData("manifest", "{\"images\":[{}]}")]
    [InlineData("targets", "[{\"sourcePath\":\"uploads/a\"}]")]
    [InlineData("student-raw", "[{\"type\":\"mistake\"}]")]
    public void CaptureParser_RejectsIncompleteReferences(string format, string data)
    {
        Assert.ThrowsAny<Exception>(() => StorageReferenceSource.Parse(format, data).ToArray());
    }

    [Fact]
    public void CaptureParser_DoesNotGuessPathsFromFreeText()
    {
        Assert.Empty(StorageReferenceSource.Parse("paths", "[]"));
        Assert.Equal(new[] { "uploads/case A.jpg" }, StorageReferenceSource.Parse("manifest", """
            {"images":[{"path":"uploads/case A.jpg","type":"homework"}],"comments":"uploads/guess.jpg"}
            """));
        Assert.Throws<JsonException>(() => StorageReferenceSource.Parse("paths", "{\"message\":\"uploads/guess.jpg\"}"));
    }
}
