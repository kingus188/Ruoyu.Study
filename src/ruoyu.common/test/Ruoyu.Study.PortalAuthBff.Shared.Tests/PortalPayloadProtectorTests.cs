using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class PortalPayloadProtectorTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-protection-test-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _operator;
    private readonly Guid _oldKey;
    private static readonly byte[] Payload = [0, 255, .. Encoding.UTF8.GetBytes("SYNTHETIC-PAYLOAD-你好")];

    public PortalPayloadProtectorTests()
    {
        Directory.CreateDirectory(_directory);
        _operator = new ServiceCollection().AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(_directory)).Services.BuildServiceProvider();
        _oldKey = _operator.GetRequiredService<IKeyManager>()
            .CreateNewKey(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(1)).KeyId;
    }

    private static PortalPayloadContext Context(bool completion = false, string? field = null, string value = "changed", long version = 1)
    {
        string Text(string name, string original) => field == name ? value : original;
        return new PortalPayloadContext
        {
            Purpose = completion ? PortalPayloadPurpose.Completion : PortalPayloadPurpose.RootRefresh,
            Issuer = Text("issuer", "https://synthetic-issuer"), Subject = Text("subject", "SYNTHETIC-ACCOUNT"),
            RootId = Text("root", "root:a|b"), OriginalApplication = Text("original", "USER"),
            AuthenticationEpoch = Text("epoch", "epoch-1"), CredentialVersion = version,
            TransactionId = completion ? Text("transaction", "transaction-1") : null,
            TargetApplication = completion ? Text("target", "TEACHER") : null,
            TargetBindingId = completion ? Text("binding", "binding-1") : null,
            BindingGeneration = completion ? (field == "generation" ? 2 : 1) : null
        };
    }

    private PortalPayloadProtector Reader(string? path = null)
    {
        Assert.True(PortalPayloadProtector.TryCreate(path ?? _directory, out var result));
        return Assert.IsType<PortalPayloadProtector>(result);
    }

    private static byte[] Protect(PortalPayloadProtector reader, PortalPayloadContext context, byte[]? payload = null)
    {
        Assert.True(reader.TryProtect(context, payload ?? Payload, out var result));
        return Assert.IsType<byte[]>(result);
    }

    private static void Reject(PortalPayloadProtector reader, PortalPayloadContext? context, byte[] envelope)
    {
        Assert.False(reader.TryUnprotect(context, envelope, out var result));
        Assert.Null(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndependentReadersAndRestartRoundTripRandomizedBinaryPayloads(bool completion)
    {
        var context = Context(completion);
        byte[] cipher;
        using (var first = Reader())
        using (var second = Reader())
        {
            cipher = Protect(first, context);
            Assert.NotEqual(cipher, Protect(first, context));
            Assert.True(second.TryUnprotect(context, cipher, out var result));
            Assert.Equal(Payload, result);
            Reject(second, Context(!completion), cipher);
        }
        using var restarted = Reader();
        Assert.True(restarted.TryUnprotect(context, cipher, out var restored));
        Assert.Equal(Payload, restored);
    }

    [Theory]
    [InlineData("issuer")]
    [InlineData("subject")]
    [InlineData("root")]
    [InlineData("original")]
    [InlineData("epoch")]
    [InlineData("transaction")]
    [InlineData("target")]
    [InlineData("binding")]
    [InlineData("generation")]
    public void EveryMetadataFieldIsAuthenticated(string field)
    {
        using var reader = Reader();
        Reject(reader, Context(true, field), Protect(reader, Context(true)));
        if (new[] { "issuer", "subject", "root", "original", "epoch" }.Contains(field))
            Reject(reader, Context(false, field), Protect(reader, Context()));
    }

    [Fact]
    public void VersionsPurposeAndApplicationAreAuthenticated()
    {
        using var reader = Reader();
        foreach (var completion in new[] { false, true })
        {
            var cipher = Protect(reader, Context(completion));
            Reject(reader, Context(completion, version: 2), cipher);
            cipher[0] = 2;
            Reject(reader, Context(completion), cipher);
        }
        var foreign = DataProtectionProvider.Create(new DirectoryInfo(_directory), options =>
            options.SetApplicationName("different-application").DisableAutomaticKeyGeneration());
        var protectedBytes = Scope(foreign, Context()).Protect(Payload);
        Reject(reader, Context(), [1, .. protectedBytes]);
        var unknownVersion = Scope(DataProtectionProvider.Create(new DirectoryInfo(_directory), options =>
            options.SetApplicationName(PortalPayloadProtector.ApplicationName).DisableAutomaticKeyGeneration()), Context(), "PortalPayload.v2").Protect(Payload);
        Reject(reader, Context(), [1, .. unknownVersion]);
    }

    private static IDataProtector Scope(IDataProtectionProvider provider, PortalPayloadContext c, string version = "PortalPayload.v1")
    {
        var fields = new[] { version, "RootRefresh", c.Issuer, c.Subject, c.RootId, c.OriginalApplication, c.AuthenticationEpoch, "1" };
        var protector = provider.CreateProtector(fields[0]);
        foreach (var field in fields.Skip(1)) protector = protector.CreateProtector(field);
        return protector;
    }

    [Fact]
    public void ExactUnicodeAndDelimitedFieldsRemainDistinct()
    {
        using var reader = Reader();
        foreach (var pair in new[] { ("a|b", "a:b"), ("é", "e\u0301"), ("A", "a"), (" account ", "account"), ("a\0b", "ab") })
        {
            var original = Context(field: "subject", value: pair.Item1);
            var cipher = Protect(reader, original);
            Assert.True(reader.TryUnprotect(original, cipher, out var output));
            Assert.Equal(Payload, output);
            Reject(reader, Context(field: "subject", value: pair.Item2), cipher);
        }
        var a = new PortalPayloadContext { Purpose = PortalPayloadPurpose.RootRefresh, Issuer = "a|b", Subject = "c", RootId = "r", OriginalApplication = "o", AuthenticationEpoch = "e", CredentialVersion = 1 };
        var b = new PortalPayloadContext { Purpose = PortalPayloadPurpose.RootRefresh, Issuer = "a", Subject = "b|c", RootId = "r", OriginalApplication = "o", AuthenticationEpoch = "e", CredentialVersion = 1 };
        Reject(reader, b, Protect(reader, a));
    }

    [Theory]
    [InlineData(61439, true)]
    [InlineData(61440, true)]
    [InlineData(61441, false)]
    [InlineData(0, false)]
    public void PlaintextBounds(int length, bool expected)
    {
        using var reader = Reader();
        var bytes = new byte[length];
        Assert.Equal(expected, reader.TryProtect(Context(), bytes, out var cipher));
        Assert.Equal(new byte[length], bytes);
        if (!expected) { Assert.Null(cipher); return; }
        Assert.InRange(cipher!.Length, 2, PortalPayloadProtector.MaxEnvelopeBytes);
        Assert.True(reader.TryUnprotect(Context(), cipher, out var output));
        Assert.Equal(bytes, output);
    }

    [Fact]
    public void ContextBoundsAndInvalidFieldsFailBeforeProtection()
    {
        using var reader = Reader();
        foreach (var length in new[] { 2047, 2048, 2049 })
        {
            Assert.Equal(length <= 2048, reader.TryProtect(Context(field: "subject", value: new string('x', length)), Payload, out _));
        }
        Assert.True(reader.TryProtect(Context(field: "subject", value: new string('é', 1024)), Payload, out _));
        foreach (var invalid in new[] { "", "\ud800", new string('é', 1025) })
            Assert.False(reader.TryProtect(Context(field: "subject", value: invalid), Payload, out _));
        foreach (var version in new long[] { 0, -1 })
            Assert.False(reader.TryProtect(Context(version: version), Payload, out _));
        foreach (var context in new PortalPayloadContext?[] { null, new(), new() { Purpose = (PortalPayloadPurpose)99 },
            new() { Purpose = PortalPayloadPurpose.Completion, CredentialVersion = 1, BindingGeneration = 0 },
            new() { Purpose = PortalPayloadPurpose.RootRefresh, CredentialVersion = 1, TransactionId = "extra" } })
        {
            Assert.False(reader.TryProtect(context, Payload, out var output));
            Assert.Null(output);
            Reject(reader, context, Protect(reader, Context()));
        }
        // Eight text fields can reach the aggregate limit while each remains <= 2 KiB.
        // Four-byte framing for all twelve segments; fixed strings and two numeric values are included.
        var fixedSize = 12 * 4 + Encoding.UTF8.GetByteCount("PortalPayload.v1Completion11");
        foreach (var delta in new[] { -1, 0, 1 })
        {
            var lastLength = 16384 + delta - fixedSize - 7 * 2048;
            var text = new string('x', 2048);
            var context = new PortalPayloadContext { Purpose = PortalPayloadPurpose.Completion, Issuer = text, Subject = text,
                RootId = text, OriginalApplication = text, AuthenticationEpoch = text, TransactionId = text, TargetApplication = text,
                TargetBindingId = new string('y', lastLength), CredentialVersion = 1, BindingGeneration = 1 };
            Assert.Equal(delta <= 0, reader.TryProtect(context, Payload, out _));
        }
    }

    [Fact]
    public void MalformedTamperedAndOversizeEnvelopesNeverReturnPlaintext()
    {
        using var reader = Reader();
        var cipher = Protect(reader, Context());
        for (var index = 0; index < cipher.Length; index++)
        {
            var corrupt = cipher.ToArray(); corrupt[index] ^= 1;
            Reject(reader, Context(), corrupt);
        }
        for (var length = 0; length < cipher.Length; length++) Reject(reader, Context(), cipher[..length]);
        foreach (var length in new[] { 65535, 65536, 65537 })
        {
            var malformed = new byte[length]; malformed[0] = 1;
            Reject(reader, Context(), malformed);
        }
        // Even an authenticated framework payload exceeding the public plaintext ceiling is rejected.
        var provider = DataProtectionProvider.Create(new DirectoryInfo(_directory), options => options
            .SetApplicationName(PortalPayloadProtector.ApplicationName).DisableAutomaticKeyGeneration());
        foreach (var length in new[] { 0, 61441 })
            Reject(reader, Context(), [1, .. Scope(provider, Context()).Protect(new byte[length])]);
        Assert.True(reader.TryUnprotect(Context(), cipher, out var valid));
        Assert.Equal(Payload, valid);
    }

    [Fact]
    public void RotationRetentionRemovalAndRevocationUseRealFrameworkKeys()
    {
        byte[] oldCipher;
        using (var old = Reader()) oldCipher = Protect(old, Context());
        var manager = _operator.GetRequiredService<IKeyManager>();
        var next = manager.CreateNewKey(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(3));
        byte[] newCipher;
        using (var current = Reader())
        {
            newCipher = Protect(current, Context());
            // Test-only inspection of documented framework key id; production code never parses it.
            Assert.Equal(next.KeyId, new Guid(newCipher.AsSpan(5, 16)));
            Assert.True(current.TryUnprotect(Context(), oldCipher, out var oldResult));
            Assert.Equal(Payload, oldResult);
        }
        var oldPath = Path.Combine(_directory, $"key-{_oldKey}.xml");
        var backup = File.ReadAllBytes(oldPath);
        File.Delete(oldPath);
        using (var restarted = Reader())
        {
            Reject(restarted, Context(), oldCipher);
            Assert.True(restarted.TryUnprotect(Context(), newCipher, out var result));
            Assert.Equal(Payload, result);
        }
        File.WriteAllBytes(oldPath, backup);
        CryptographicOperations.ZeroMemory(backup);
        manager.RevokeKey(_oldKey, "Synthetic test revocation");
        using var revoked = Reader();
        Reject(revoked, Context(), oldCipher);
        Assert.True(revoked.TryUnprotect(Context(), newCipher, out _));
    }

    [Fact]
    public void ExternalRingFailuresDoNotCreateKeysOrModifyHostProvider()
    {
        using var host = new ServiceCollection().AddDataProtection().UseEphemeralDataProtectionProvider().Services.BuildServiceProvider();
        var hostProvider = host.GetRequiredService<IDataProtectionProvider>();
        var hostProtector = hostProvider.CreateProtector("unrelated-host-cookie");
        var hostCipher = hostProtector.Protect(Payload);
        foreach (var path in new string?[] { null, "", "relative-path", Path.Combine(_directory, "missing"), Path.Combine(_directory, $"key-{_oldKey}.xml") })
        {
            Assert.False(PortalPayloadProtector.TryCreate(path, out var result));
            Assert.Null(result);
        }
        var empty = Path.Combine(_directory, "empty"); Directory.CreateDirectory(empty);
        Assert.False(PortalPayloadProtector.TryCreate(empty, out _));
        Assert.Empty(Directory.GetFiles(empty));
        File.WriteAllText(Path.Combine(empty, "key-malformed.xml"), "<key>SYNTHETIC-PATH-CANARY");
        Assert.False(PortalPayloadProtector.TryCreate(empty, out _));
        Assert.Single(Directory.GetFiles(empty));
        Assert.Same(hostProvider, host.GetRequiredService<IDataProtectionProvider>());
        Assert.Equal(Payload, hostProtector.Unprotect(hostCipher));
        Assert.False(Directory.Exists(Path.Combine(_directory, "missing")));
        using var foreignRing = new PortalPayloadProtectorTests();
        using var foreignReader = foreignRing.Reader();
        using var ownReader = Reader();
        Reject(foreignReader, Context(), Protect(ownReader, Context()));
    }

    [Fact]
    public void AllRevokedOrInvalidDescriptorsFailWithoutWritingKeys()
    {
        var manager = _operator.GetRequiredService<IKeyManager>();
        manager.RevokeKey(_oldKey, "Synthetic revocation");
        var snapshot = Directory.GetFiles(_directory).ToDictionary(path => path, File.ReadAllBytes);
        Assert.False(PortalPayloadProtector.TryCreate(_directory, out var revoked));
        Assert.Null(revoked);
        Assert.Equal(snapshot.Keys.Order(), Directory.GetFiles(_directory).Order());
        foreach (var pair in snapshot)
        {
            Assert.Equal(pair.Value, File.ReadAllBytes(pair.Key));
            CryptographicOperations.ZeroMemory(pair.Value);
        }
        var malformed = Path.Combine(_directory, "malformed");
        Directory.CreateDirectory(malformed);
        File.WriteAllText(Path.Combine(malformed, "key-invalid.xml"),
            "<key id='00000000-0000-0000-0000-000000000001' version='1'><descriptor>SYNTHETIC-KEY-CANARY</descriptor></key>");
        Assert.False(PortalPayloadProtector.TryCreate(malformed, out var invalid));
        Assert.Null(invalid);
        Assert.Single(Directory.GetFiles(malformed));
    }

    [Fact]
    public void DeletingKeyIsNotLiveRevocationButRestartFailsClosed()
    {
        using var running = Reader();
        var cipher = Protect(running, Context());
        File.Delete(Path.Combine(_directory, $"key-{_oldKey}.xml"));
        Assert.True(running.TryUnprotect(Context(), cipher, out var result));
        Assert.Equal(Payload, result);
        Assert.False(PortalPayloadProtector.TryCreate(_directory, out var restarted));
        Assert.Null(restarted);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public void ReadOnlyFilesAreUnchangedAndUnreadableFilesFailSafely()
    {
        if (OperatingSystem.IsWindows()) return;
        var files = Directory.GetFiles(_directory);
        var snapshots = files.ToDictionary(path => path, File.ReadAllBytes);
        try
        {
            foreach (var file in files) File.SetUnixFileMode(file, UnixFileMode.UserRead);
            File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            using (var reader = Reader())
            {
                var cipher = Protect(reader, Context());
                Assert.True(reader.TryUnprotect(Context(), cipher, out _));
                Assert.Equal(files, Directory.GetFiles(_directory));
                foreach (var file in files) Assert.Equal(snapshots[file], File.ReadAllBytes(file));
            }
            foreach (var file in files) File.SetUnixFileMode(file, UnixFileMode.None);
            var denial = Record.Exception(() => File.ReadAllBytes(files[0]));
            if (denial is UnauthorizedAccessException)
            {
                Assert.False(PortalPayloadProtector.TryCreate(_directory, out var result));
                Assert.Null(result);
            }
            else
            {
                // Privileged runners may bypass Unix permission bits. An exclusive lock still
                // supplies a real IO failure without depending on the runner's privilege level.
                Assert.Null(denial);
                using var locked = new FileStream(files[0], FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Throws<IOException>(() => File.ReadAllBytes(files[0]));
                Assert.False(PortalPayloadProtector.TryCreate(_directory, out var result));
                Assert.Null(result);
            }
        }
        finally
        {
            File.SetUnixFileMode(_directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            foreach (var file in files) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            foreach (var bytes in snapshots.Values) CryptographicOperations.ZeroMemory(bytes);
        }
    }

    [Fact]
    public async Task ParallelCallsAreIndependentAndFailuresArePrivate()
    {
        using var reader = Reader();
        var payloadCopy = Payload.ToArray();
        var results = await Task.WhenAll(Enumerable.Range(0, 100).Select(index => Task.Run(() =>
        {
            var context = Context(index % 2 == 0, "subject", "SYNTHETIC-ACCOUNT-" + index);
            var payload = Encoding.UTF8.GetBytes("SYNTHETIC-PAYLOAD-" + index);
            var cipher = Protect(reader, context, payload);
            Reject(reader, Context(), cipher);
            Assert.True(reader.TryUnprotect(context, cipher, out var result));
            Assert.Equal(payload, result);
            Assert.Equal("PortalPayloadContext", context.ToString());
            return Convert.ToBase64String(cipher);
        })));
        Assert.Equal(100, results.Distinct().Count());
        Assert.Equal(payloadCopy, Payload);
        Assert.Equal("PortalPayloadProtector", reader.ToString());
        var saved = Protect(reader, Context());
        var savedCopy = saved.ToArray();
        Assert.True(reader.TryUnprotect(Context(), saved, out _));
        Assert.Equal(savedCopy, saved);
        reader.Dispose();
        Assert.False(reader.TryProtect(Context(), Payload, out var failure));
        Assert.Null(failure);
        Reject(reader, Context(), saved);
    }

    public void Dispose()
    {
        _operator.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
