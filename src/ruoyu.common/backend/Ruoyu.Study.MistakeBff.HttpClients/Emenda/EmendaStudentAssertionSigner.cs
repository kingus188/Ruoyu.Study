using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaStudentAssertionSigner : IDisposable
{
    private readonly object gate = new();
    private readonly RSA? key;
    private readonly string issuer;
    private readonly string audience;
    private readonly string caller;
    private bool disposed;
    private static readonly string Header = Encode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "emenda-student-assertion+jwt" }));

    public EmendaStudentAssertionSigner(EmendaServiceOptions options)
    {
        options.Validate();
        issuer = options.StudentAssertionIssuer;
        audience = options.StudentAssertionAudience;
        caller = options.CallerName;
        if (string.IsNullOrEmpty(options.StudentAssertionPrivateKeyPath)) return;
        RSA? imported = null;
        try
        {
            if (new FileInfo(options.StudentAssertionPrivateKeyPath).Length > 65536) throw new CryptographicException();
            var bytes = File.ReadAllBytes(options.StudentAssertionPrivateKeyPath);
            try
            {
                imported = RSA.Create();
                if (bytes.AsSpan().StartsWith("-----BEGIN"u8))
                {
                    var pem = Encoding.UTF8.GetChars(bytes);
                    try { imported.ImportFromPem(pem); }
                    finally { Array.Clear(pem); }
                }
                else
                {
                    imported.ImportPkcs8PrivateKey(bytes, out var consumed);
                    if (consumed != bytes.Length) throw new CryptographicException();
                }
                if (imported.KeySize < 2048) throw new CryptographicException();
                _ = imported.SignData(ReadOnlySpan<byte>.Empty, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            key = imported;
            options.SetSigningKeyValidated();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException or NotSupportedException)
        {
            imported?.Dispose();
            throw new InvalidOperationException("Student assertion signing key is invalid or unavailable.");
        }
    }

    public string SignMcp(string studentId) => Sign(studentId, "mcp-read", "/api/mcp");

    public string SignMcpRead(string studentId, string operation) =>
        Sign(studentId, "mcp-read:" + operation, "/api/mcp");

    public string SignMcpExam(string studentId, string operation, string delegation) =>
        Sign(studentId, "mcp-exam:" + operation + ":" + delegation, "/api/mcp");

    public string Sign(string studentId) => Sign(studentId, "worksheet-images-upload", "/api/intake/extractions/images");

    internal string Sign(string studentId, string purpose, string route)
    {
        if (!ValidStudent(studentId)) throw new EmendaFailureException(400, "EMENDA_INVALID_REQUEST");
        lock (gate)
        {
            if (disposed || key == null) throw new EmendaFailureException(503, "EMENDA_UNAVAILABLE");
            try
            {
                var issued = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var payload = Encode(JsonSerializer.SerializeToUtf8Bytes(new
                {
                    iss = issuer, aud = audience, caller, sub = studentId,
                    purpose, route, iat = issued, exp = issued + 60
                }));
                var signingInput = Header + "." + payload;
                return signingInput + "." + Encode(key.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            }
            catch (CryptographicException) { throw new EmendaFailureException(503, "EMENDA_UNAVAILABLE"); }
        }
    }

    internal static bool ValidStudent(string? value) => value is { Length: >= 1 and <= 36 }
        && char.IsAsciiLetterOrDigit(value[0]) && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            key?.Dispose();
        }
    }
}
