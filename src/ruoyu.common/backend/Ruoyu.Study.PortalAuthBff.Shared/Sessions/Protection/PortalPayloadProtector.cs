using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

/// <summary>
/// Opt-in protection only: no session authority, persistence, host DI registration or key provisioning.
/// All failures return false and a null output, without exposing framework exceptions or logging secrets.
/// Dispose after callers have stopped; successful output buffers belong to the caller.
/// </summary>
public sealed class PortalPayloadProtector : IDisposable
{
    public const string ApplicationName = "Ruoyu.Study.PortalSwitching.v1";
    public const int MaxPlaintextBytes = 60 * 1024;
    public const int MaxEnvelopeBytes = 64 * 1024;
    public const int MaxTextBytes = 2 * 1024;
    public const int MaxContextBytes = 16 * 1024;
    private const string EnvelopePurpose = "PortalPayload.v1";
    private const byte EnvelopeVersion = 1;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly ServiceProvider _services;
    private readonly IDataProtectionProvider _provider;
    private bool _disposed;

    private PortalPayloadProtector(ServiceProvider services)
    {
        _services = services;
        _provider = services.GetRequiredService<IDataProtectionProvider>();
    }

    /// <summary>Requires an existing absolute external ring path. Never creates directories or keys.</summary>
    public static bool TryCreate(string? keyDirectory, out PortalPayloadProtector? protector)
    {
        protector = null;
        ServiceProvider? services = null;
        try
        {
            if (string.IsNullOrWhiteSpace(keyDirectory) || !Path.IsPathFullyQualified(keyDirectory) ||
                !Directory.Exists(keyDirectory))
                return false;

            var registrations = new ServiceCollection();
            registrations.AddDataProtection().SetApplicationName(ApplicationName).DisableAutomaticKeyGeneration();
            registrations.Configure<KeyManagementOptions>(options =>
                options.XmlRepository = new ReadOnlyPortalKeyRepository(keyDirectory));
            // This private container has no logging providers and cannot replace host protection services.
            services = registrations.BuildServiceProvider();
            var keys = services.GetRequiredService<IKeyManager>().GetAllKeys();
            if (keys.Count == 0)
                return false;
            foreach (var key in keys)
            {
                if (key.CreateEncryptor() is null)
                    return false;
            }
            // Force lazy framework key selection now; disabled generation must fail on unusable rings.
            services.GetRequiredService<IDataProtectionProvider>().CreateProtector("PortalPayload.readiness.v1")
                .Protect(new byte[] { 0 });
            protector = new PortalPayloadProtector(services);
            services = null;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            services?.Dispose();
        }
    }

    public bool TryProtect(PortalPayloadContext? context, ReadOnlySpan<byte> plaintext, out byte[]? envelope)
    {
        envelope = null;
        byte[]? copy = null;
        try
        {
            if (_disposed || plaintext.Length is < 1 or > MaxPlaintextBytes || !TryGetProtector(context, out var scoped))
                return false;
            copy = plaintext.ToArray();
            var encrypted = scoped.Protect(copy);
            if (encrypted.Length > MaxEnvelopeBytes - 1)
                return false;
            envelope = new byte[encrypted.Length + 1];
            envelope[0] = EnvelopeVersion;
            encrypted.CopyTo(envelope, 1);
            return true;
        }
        catch (Exception)
        {
            envelope = null;
            return false;
        }
        finally
        {
            if (copy is not null) CryptographicOperations.ZeroMemory(copy);
        }
    }

    public bool TryUnprotect(PortalPayloadContext? context, ReadOnlySpan<byte> envelope, out byte[]? plaintext)
    {
        plaintext = null;
        byte[]? decrypted = null;
        try
        {
            if (_disposed || envelope.Length is < 2 or > MaxEnvelopeBytes || envelope[0] != EnvelopeVersion ||
                !TryGetProtector(context, out var scoped))
                return false;
            decrypted = scoped.Unprotect(envelope[1..].ToArray());
            if (decrypted.Length is < 1 or > MaxPlaintextBytes)
                return false;
            plaintext = decrypted;
            decrypted = null;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (decrypted is not null) CryptographicOperations.ZeroMemory(decrypted);
        }
    }

    private bool TryGetProtector(PortalPayloadContext? context, out IDataProtector scoped)
    {
        scoped = null!;
        if (context is null || context.CredentialVersion <= 0)
            return false;
        string[] fields;
        if (context.Purpose == PortalPayloadPurpose.RootRefresh)
        {
            if (context.TransactionId is not null || context.TargetApplication is not null ||
                context.TargetBindingId is not null || context.BindingGeneration is not null)
                return false;
            fields = [EnvelopePurpose, "RootRefresh", context.Issuer, context.Subject, context.RootId,
                context.OriginalApplication, context.AuthenticationEpoch,
                context.CredentialVersion.ToString(CultureInfo.InvariantCulture)];
        }
        else if (context.Purpose == PortalPayloadPurpose.Completion && context.BindingGeneration > 0)
        {
            fields = [EnvelopePurpose, "Completion", context.Issuer, context.Subject, context.RootId,
                context.OriginalApplication, context.AuthenticationEpoch,
                context.CredentialVersion.ToString(CultureInfo.InvariantCulture), context.TransactionId!,
                context.TargetApplication!, context.TargetBindingId!,
                context.BindingGeneration.Value.ToString(CultureInfo.InvariantCulture)];
        }
        else return false;

        // Accounting is four bytes of length framing plus strict UTF-8 bytes per purpose segment.
        // The framework itself encodes ordered purpose segments unambiguously; no delimiter joins.
        var size = 0;
        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field) || field.Length > MaxTextBytes)
                return false;
            var bytes = StrictUtf8.GetByteCount(field);
            if (bytes > MaxTextBytes) return false;
            size += 4 + bytes;
            if (size > MaxContextBytes) return false;
        }
        scoped = _provider.CreateProtector(fields[0]);
        foreach (var field in fields.AsSpan(1)) scoped = scoped.CreateProtector(field);
        return true;
    }

    public void Dispose()
    {
        _disposed = true;
        _services.Dispose();
    }

    public override string ToString() => nameof(PortalPayloadProtector);
}
