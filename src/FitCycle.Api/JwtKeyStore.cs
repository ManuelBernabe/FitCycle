using System.Security.Cryptography;
using System.Text;

namespace FitCycle.Api;

/// <summary>Signing key fallback when Jwt:SecretKey is missing or is the public repo value.</summary>
public static class JwtKeyStore
{
    // The value committed in appsettings.json — public, so never acceptable in production.
    private const string PublicDevKey = "FitCycle-Dev-Secret-Key-Must-Be-At-Least-32-Bytes-Long!!";
    private const string FileName = "jwt-signing.key";

    public static bool IsWeakOrPublic(string? key) =>
        string.IsNullOrWhiteSpace(key) || key == PublicDevKey || Encoding.UTF8.GetByteCount(key) < 32;

    /// <summary>Reads the key kept next to the DB, creating a random 64-byte one the first time.</summary>
    public static string LoadOrCreate(string dir)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, FileName);
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (!IsWeakOrPublic(existing)) return existing;
        }
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        File.WriteAllText(path, key);
        return key;
    }
}
