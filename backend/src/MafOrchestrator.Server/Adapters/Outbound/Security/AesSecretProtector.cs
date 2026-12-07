using System.Security.Cryptography;
using System.Text;
using MafOrchestrator.Core.Ports.Outbound;
using Microsoft.Extensions.Options;

namespace MafOrchestrator.Server.Adapters.Outbound.Security;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>
    /// Base64-encoded 32-byte key (or arbitrary passphrase hashed with SHA-256) used for AES-256-GCM.
    /// </summary>
    public string? EncryptionKey { get; set; }

    /// <summary>
    /// Allows outbound HTTP/MCP tool calls to localhost or RFC1918 private networks.
    /// Recommended true for local dev (Ollama/local MCPs) and false in untrusted multi-tenant production.
    /// </summary>
    public bool AllowPrivateNetworkTargets { get; set; } = true;
}

public sealed class AesSecretProtector : ISecretProtector
{
    private readonly byte[] _key;

    public AesSecretProtector(IOptions<SecurityOptions> options)
    {
        var rawKey = options.Value.EncryptionKey;
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            rawKey = "maf-agent-orchestrator-local-dev-key-change-in-production";
        }

        try
        {
            var decoded = Convert.FromBase64String(rawKey);
            _key = decoded.Length == 32 ? decoded : SHA256.HashData(decoded);
        }
        catch (FormatException)
        {
            _key = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        }
    }

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
        {
            return string.Empty;
        }

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, nonce.Length + tag.Length, cipherBytes.Length);

        return Convert.ToBase64String(combined);
    }

    public string Unprotect(string ciphertext)
    {
        if (string.IsNullOrEmpty(ciphertext))
        {
            return string.Empty;
        }

        var combined = Convert.FromBase64String(ciphertext);
        if (combined.Length < 28)
        {
            throw new CryptographicException("Invalid protected payload.");
        }

        var nonce = combined.AsSpan(0, 12);
        var tag = combined.AsSpan(12, 16);
        var cipher = combined.AsSpan(28);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }

    public string Mask(string plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext))
        {
            return "****";
        }

        var trimmed = plaintext.Trim();
        if (trimmed.Length <= 8)
        {
            return "****";
        }

        return $"{trimmed[..3]}...{trimmed[^4..]}";
    }
}
