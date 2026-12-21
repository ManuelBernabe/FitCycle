using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FitCycle.Api.Endpoints;
using FitCycle.Api.Push;
using FitCycle.Infrastructure.Entities;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FitCycle.Api.Tests;

/// <summary>
/// Rest-over push notifications: the crypto matches the RFC test vector, the VAPID token
/// verifies, and the endpoints schedule / cancel / deliver to the right device only.
/// </summary>
public class RestPushE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public RestPushE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private sealed class FakeSender : IPushSender
    {
        public readonly ConcurrentQueue<(string Endpoint, string Payload)> Sent = new();
        public PushResult Next = PushResult.Sent;
        /// <summary>Results to return first, before falling back to <see cref="Next"/>.</summary>
        public readonly ConcurrentQueue<PushResult> Script = new();
        public int Calls;
        public Task<PushResult> SendAsync(PushSubscriptionEntity sub, string payloadJson, int ttlSeconds, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            var result = Script.TryDequeue(out var r) ? r : Next;
            if (result == PushResult.Sent) Sent.Enqueue((sub.Endpoint, payloadJson));
            return Task.FromResult(result);
        }
    }

    // ── Crypto ──

    [Fact]
    public void Encrypt_matches_RFC8291_appendix_A()
    {
        var plaintext = Encoding.UTF8.GetBytes("When I grow up, I want to be a watermelon");
        var asPublic = WebPushCrypto.FromB64Url("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        var asPrivate = WebPushCrypto.FromB64Url("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw");
        var uaPublic = WebPushCrypto.FromB64Url("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4");
        var auth = WebPushCrypto.FromB64Url("BTBZMqHH6r4Tts7J_aSIgg");
        var salt = WebPushCrypto.FromB64Url("DGv6ra1nlYgDCS1FRnbzlw");

        var body = WebPushCrypto.Encrypt(plaintext, uaPublic, auth, WebPushCrypto.PublicParams(asPublic, asPrivate), salt);

        Assert.Equal(
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN",
            WebPushCrypto.B64Url(body));
    }

    [Fact]
    public void Vapid_jwt_is_a_valid_ES256_token_for_the_push_origin()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(true);
        var jwt = WebPushCrypto.VapidJwt("https://web.push.apple.com", "mailto:x@example.com", p, DateTimeOffset.UtcNow);
        var parts = jwt.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), WebPushCrypto.FromB64Url(parts[2]),
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        using var claims = JsonDocument.Parse(WebPushCrypto.FromB64Url(parts[1]));
        Assert.Equal("https://web.push.apple.com", claims.RootElement.GetProperty("aud").GetString());
        var exp = DateTimeOffset.FromUnixTimeSeconds(claims.RootElement.GetProperty("exp").GetInt64());
        Assert.InRange(exp, DateTimeOffset.UtcNow.AddHours(1), DateTimeOffset.UtcNow.AddHours(24));
    }

    [Theory]
    [InlineData("https://web.push.apple.com/QGx", true)]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/x", true)]
    [InlineData("https://wns2-db5p.notify.windows.com/w/?token=x", true)]
    [InlineData("http://web.push.apple.com/x", false)]
    [InlineData("https://evil.example.com/push.apple.com", false)]
    [InlineData("https://notpush.apple.com.evil.io/x", false)]
    [InlineData("https://127.0.0.1/x", false)]
    [InlineData("https://web.push.apple.com:8443/x", false)]
    public void Only_real_push_services_are_accepted(string endpoint, bool ok) =>
        Assert.Equal(ok, WorkoutEndpoints.IsAllowedPushEndpoint(endpoint));

    // ── Endpoints ──

    private static (string P256dh, string Auth) BrowserKeys()
    {
        using var ua = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return (WebPushCrypto.B64Url(WebPushCrypto.PublicPoint(ua.ExportParameters(false))), WebPushCrypto.B64Url(RandomNumberGenerator.GetBytes(16)));
    }

    private static async Task<HttpClient> Login(HttpClient client, string username, string password)
    {
        var res = await client.PostAsJsonAsync("/auth/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    [Fact]
    public async Task Rest_push_is_sent_after_the_rest_and_can_be_cancelled()
    {
        var fake = new FakeSender();
        using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPushSender>(fake)));
        var client = await Login(app.CreateClient(), "admin", "Admin123!");

        var key = await client.GetFromJsonAsync<JsonElement>("/push/vapid-public-key");
        Assert.Equal(65, WebPushCrypto.FromB64Url(key.GetProperty("publicKey").GetString()!).Length);

        var (p256dh, auth) = BrowserKeys();
        var endpoint = "https://web.push.apple.com/test-" + Guid.NewGuid().ToString("N");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh, auth })).StatusCode);
        // Re-subscribing the same device is an idempotent upsert.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh, auth })).StatusCode);

        // Cancelled rest: nothing is sent.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 1, title = "x", body = "y" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/push/rest/cancel", new { endpoint })).StatusCode);
        await Task.Delay(TimeSpan.FromSeconds(1) + RestPushScheduler.Grace + TimeSpan.FromMilliseconds(700));
        Assert.Empty(fake.Sent);

        // Real rest: delivered once, after rest + grace, to this device only.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/rest",
            new { endpoint, seconds = 1, title = "⏰ Descanso terminado", body = "Siguiente: Press banca" })).StatusCode);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.Empty(fake.Sent); // not before the grace period
        for (var i = 0; i < 30 && fake.Sent.IsEmpty; i++) await Task.Delay(100);
        Assert.Single(fake.Sent);
        Assert.True(fake.Sent.TryPeek(out var sent));
        Assert.Equal(endpoint, sent.Endpoint);
        using var payload = JsonDocument.Parse(sent.Payload);
        Assert.Equal("⏰ Descanso terminado", payload.RootElement.GetProperty("title").GetString());
        Assert.Equal("fc-rest", payload.RootElement.GetProperty("tag").GetString());

        // Bad input.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/push/rest", new { endpoint = "https://web.push.apple.com/unknown", seconds = 30 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/push/subscribe", new { endpoint = "https://evil.example.com/x", p256dh, auth })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh = "AAAA", auth })).StatusCode);

        // Unsubscribe removes the device.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/push/unsubscribe", new { endpoint })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 30 })).StatusCode);
    }

    [Fact]
    public async Task Test_push_reports_expired_subscriptions_and_removes_them()
    {
        var fake = new FakeSender();
        using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPushSender>(fake)));
        var client = await Login(app.CreateClient(), "admin", "Admin123!");
        var (p256dh, auth) = BrowserKeys();
        var endpoint = "https://fcm.googleapis.com/fcm/send/" + Guid.NewGuid().ToString("N");
        await client.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh, auth });

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/test", new { endpoint, title = "t", body = "b" })).StatusCode);
        Assert.Single(fake.Sent);

        // Brand-new subscription answering 410 (push service still propagating it):
        // retried once, delivered, and kept.
        RestPushScheduler.YoungRetryDelay = TimeSpan.FromMilliseconds(50);
        fake.Script.Enqueue(PushResult.Gone);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/push/test", new { endpoint, title = "t", body = "b" })).StatusCode);
        Assert.Equal(2, fake.Sent.Count);

        // An old subscription that the push service reports gone is deleted.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FitCycle.Infrastructure.Data.FitCycleDbContext>();
            var sub = db.PushSubscriptions.Single(s => s.Endpoint == endpoint);
            sub.CreatedAt = DateTime.UtcNow.AddDays(-3);
            db.SaveChanges();
        }
        fake.Next = PushResult.Gone;
        Assert.Equal(HttpStatusCode.BadGateway, (await client.PostAsJsonAsync("/push/test", new { endpoint, title = "t", body = "b" })).StatusCode);
        // The dead subscription was dropped: the client is told to re-subscribe.
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/push/test", new { endpoint, title = "t", body = "b" })).StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_use_or_cancel_my_device()
    {
        var fake = new FakeSender();
        using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPushSender>(fake)));
        var admin = await Login(app.CreateClient(), "admin", "Admin123!");
        var (p256dh, auth) = BrowserKeys();
        var endpoint = "https://web.push.apple.com/mine-" + Guid.NewGuid().ToString("N");
        await admin.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh, auth });

        var username = "u" + Guid.NewGuid().ToString("N")[..10];
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/users",
            new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" })).StatusCode);
        var other = await Login(app.CreateClient(), username, "Passw0rd!x");

        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 30 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/push/test", new { endpoint })).StatusCode);
        await other.PostAsJsonAsync("/push/unsubscribe", new { endpoint }); // no effect on admin's device
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 600 })).StatusCode);
        await admin.PostAsJsonAsync("/push/rest/cancel", new { endpoint });

        var anon = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/push/rest", new { endpoint, seconds = 30 })).StatusCode);
    }
}
