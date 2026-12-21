using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FitCycle.Infrastructure.Entities;

namespace FitCycle.Api.Push;

/// <summary>
/// Minimal, dependency-free Web Push: VAPID (RFC 8292) authentication and aes128gcm payload
/// encryption (RFC 8291 / RFC 8188), using only System.Security.Cryptography.
/// </summary>
public static class WebPushCrypto
{
    public static string B64Url(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] FromB64Url(string s)
    {
        s = s.Trim().Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    /// <summary>Uncompressed P-256 point (0x04 || X || Y) → EC parameters.</summary>
    public static ECParameters PublicParams(byte[] point, byte[]? d = null)
    {
        if (point.Length != 65 || point[0] != 0x04) throw new ArgumentException("Invalid P-256 public key.");
        return new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = point[1..33], Y = point[33..65] },
            D = d,
        };
    }

    public static byte[] PublicPoint(ECParameters p)
    {
        var point = new byte[65];
        point[0] = 0x04;
        p.Q.X!.CopyTo(point, 1);
        p.Q.Y!.CopyTo(point, 33);
        return point;
    }

    private static byte[] Hmac(byte[] key, params byte[][] parts)
    {
        using var h = new HMACSHA256(key);
        foreach (var part in parts) h.TransformBlock(part, 0, part.Length, null, 0);
        h.TransformFinalBlock([], 0, 0);
        return h.Hash!;
    }

    /// <summary>Encrypts with a fresh ephemeral key and random salt.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret)
    {
        using var eph = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, uaPublic, authSecret, eph.ExportParameters(true), RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>Deterministic core (testable against the RFC 8291 Appendix A vector).</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] uaPublic, byte[] authSecret, ECParameters asKey, byte[] salt)
    {
        using var asEcdh = ECDiffieHellman.Create(asKey);
        using var uaEcdh = ECDiffieHellman.Create(PublicParams(uaPublic));
        var ecdhSecret = asEcdh.DeriveRawSecretAgreement(uaEcdh.PublicKey);
        var asPublic = PublicPoint(asKey);

        // RFC 8291 §3.4: IKM bound to both public keys via the auth secret.
        var prkKey = Hmac(authSecret, ecdhSecret);
        var keyInfo = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(uaPublic).Concat(asPublic).ToArray();
        var ikm = Hmac(prkKey, keyInfo, [0x01]);

        // RFC 8188 §2.2/2.3: content-encryption key and nonce.
        var prk = Hmac(salt, ikm);
        var cek = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"), [0x01])[..16];
        var nonce = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"), [0x01])[..12];

        // Single record: plaintext || 0x02 (last-record delimiter, no extra padding).
        var padded = new byte[plaintext.Length + 1];
        plaintext.CopyTo(padded, 0);
        padded[^1] = 0x02;
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using (var gcm = new AesGcm(cek, 16)) gcm.Encrypt(nonce, padded, cipher, tag);

        const int recordSize = 4096;
        var body = new byte[16 + 4 + 1 + asPublic.Length + cipher.Length + tag.Length];
        var o = 0;
        salt.CopyTo(body, o); o += 16;
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(o, 4), recordSize); o += 4;
        body[o++] = (byte)asPublic.Length;
        asPublic.CopyTo(body, o); o += asPublic.Length;
        cipher.CopyTo(body, o); o += cipher.Length;
        tag.CopyTo(body, o);
        return body;
    }

    /// <summary>VAPID JWT (ES256) for the push service origin.</summary>
    public static string VapidJwt(string audience, string subject, ECParameters vapidKey, DateTimeOffset now)
    {
        var header = B64Url(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        var claims = B64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = audience,
            ["exp"] = now.AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = subject,
        }));
        var signingInput = $"{header}.{claims}";
        using var ecdsa = ECDsa.Create(vapidKey);
        var sig = ecdsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signingInput}.{B64Url(sig)}";
    }
}

/// <summary>The server's VAPID key pair, from config or generated once on the data volume.</summary>
public sealed class VapidKeys
{
    public ECParameters PrivateKey { get; }
    public string PublicKeyB64 { get; }
    public string Subject { get; }

    public VapidKeys(ECParameters key, string subject)
    {
        PrivateKey = key;
        PublicKeyB64 = WebPushCrypto.B64Url(WebPushCrypto.PublicPoint(key));
        Subject = subject;
    }

    private sealed record Stored(string PublicKey, string PrivateKey);

    /// <summary>
    /// Push:VapidPublicKey + Push:VapidPrivateKey (base64url) win; otherwise a key pair kept in
    /// vapid-keys.json next to the DB. It must survive redeploys: a new key invalidates every
    /// existing browser subscription.
    /// </summary>
    public static VapidKeys LoadOrCreate(IConfiguration config, string dir)
    {
        var subject = config["Push:Subject"] is { Length: > 0 } s ? s : "mailto:noreply@fitcycle.app";
        if (config["Push:VapidPublicKey"] is { Length: > 0 } pub && config["Push:VapidPrivateKey"] is { Length: > 0 } priv)
            return new VapidKeys(WebPushCrypto.PublicParams(WebPushCrypto.FromB64Url(pub), WebPushCrypto.FromB64Url(priv)), subject);

        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "vapid-keys.json");
        if (File.Exists(path))
        {
            try
            {
                var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path));
                if (stored is not null)
                    return new VapidKeys(WebPushCrypto.PublicParams(WebPushCrypto.FromB64Url(stored.PublicKey), WebPushCrypto.FromB64Url(stored.PrivateKey)), subject);
            }
            catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException)
            {
                Console.WriteLine($"[PUSH] Unreadable {path} ({ex.Message}) — generating a new VAPID key.");
            }
        }
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdsa.ExportParameters(true);
        File.WriteAllText(path, JsonSerializer.Serialize(new Stored(
            WebPushCrypto.B64Url(WebPushCrypto.PublicPoint(p)), WebPushCrypto.B64Url(p.D))));
        return new VapidKeys(p, subject);
    }
}

public enum PushResult { Sent, Gone, Failed }

public interface IPushSender
{
    Task<PushResult> SendAsync(PushSubscriptionEntity sub, string payloadJson, int ttlSeconds, CancellationToken ct);
}

public sealed class WebPushSender(HttpClient http, VapidKeys vapid, ILogger<WebPushSender> logger) : IPushSender
{
    public async Task<PushResult> SendAsync(PushSubscriptionEntity sub, string payloadJson, int ttlSeconds, CancellationToken ct)
    {
        try
        {
            var endpoint = new Uri(sub.Endpoint);
            var body = WebPushCrypto.Encrypt(Encoding.UTF8.GetBytes(payloadJson),
                WebPushCrypto.FromB64Url(sub.P256dh), WebPushCrypto.FromB64Url(sub.Auth));
            var jwt = WebPushCrypto.VapidJwt(endpoint.GetLeftPart(UriPartial.Authority), vapid.Subject, vapid.PrivateKey, DateTimeOffset.UtcNow);

            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
            req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            req.Content.Headers.ContentEncoding.Add("aes128gcm");
            req.Headers.TryAddWithoutValidation("Authorization", $"vapid t={jwt}, k={vapid.PublicKeyB64}");
            req.Headers.Add("TTL", ttlSeconds.ToString());
            req.Headers.Add("Urgency", "high");
            // Same topic replaces a still-undelivered rest notice instead of stacking a second one.
            req.Headers.Add("Topic", "fc-rest");

            using var res = await http.SendAsync(req, ct);
            if (res.IsSuccessStatusCode) return PushResult.Sent;
            if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return PushResult.Gone;
            var detail = await res.Content.ReadAsStringAsync(ct);
            logger.LogWarning("Push to {Host} failed: {Status} {Detail}", endpoint.Host, (int)res.StatusCode,
                detail.Length > 300 ? detail[..300] : detail);
            return PushResult.Failed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Push send error");
            return PushResult.Failed;
        }
    }
}
