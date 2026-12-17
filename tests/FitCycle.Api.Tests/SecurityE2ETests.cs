using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api;
using FitCycle.Infrastructure.Services;

namespace FitCycle.Api.Tests;

/// <summary>
/// Sign-in brute-force lockout, real server-side logout, and password change ending the
/// other sessions. Each test boots its own API so lockouts/password changes don't leak.
/// </summary>
public class SecurityE2ETests
{
    private static Task<HttpResponseMessage> Login(HttpClient c, string password, string user = "admin") =>
        c.PostAsJsonAsync("/auth/login", new { username = user, password });

    private static async Task<JsonElement> Json(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task Five_Wrong_Passwords_Lock_The_Account_Even_For_The_Right_One()
    {
        using var factory = new FitCycleApiFactory();
        var c = factory.CreateClient();

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(c, "wrong-" + i)).StatusCode);

        var locked = await Login(c, "Admin123!");
        Assert.Equal((HttpStatusCode)429, locked.StatusCode);
        Assert.True(locked.Headers.Contains("Retry-After"));
        Assert.Contains("Demasiados intentos", (await Json(locked)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Failures_Below_The_Limit_Then_Success_Reset_The_Counter()
    {
        using var factory = new FitCycleApiFactory();
        var c = factory.CreateClient();

        for (var i = 0; i < 4; i++) await Login(c, "wrong");
        Assert.Equal(HttpStatusCode.OK, (await Login(c, "Admin123!")).StatusCode);
        for (var i = 0; i < 4; i++) await Login(c, "wrong");
        Assert.Equal(HttpStatusCode.OK, (await Login(c, "Admin123!")).StatusCode);
    }

    [Fact]
    public async Task Logout_Revokes_The_Refresh_Token()
    {
        using var factory = new FitCycleApiFactory();
        var c = factory.CreateClient();
        var refresh = (await Json(await Login(c, "Admin123!"))).GetProperty("refreshToken").GetString();

        var res = await c.PostAsJsonAsync("/auth/logout", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);

        var again = await c.PostAsJsonAsync("/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
    }

    [Fact]
    public async Task Password_Change_Ends_Other_Sessions_But_Keeps_This_Device()
    {
        using var factory = new FitCycleApiFactory();
        var c = factory.CreateClient();
        var otherDevice = (await Json(await Login(c, "Admin123!"))).GetProperty("refreshToken").GetString();
        var me = await Json(await Login(c, "Admin123!"));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", me.GetProperty("accessToken").GetString());

        var res = await c.PutAsJsonAsync("/me/password", new { currentPassword = "Admin123!", newPassword = "NewPass123!" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var fresh = (await Json(res)).GetProperty("refreshToken").GetString();

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/auth/refresh", new { refreshToken = otherDevice })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/auth/refresh", new { refreshToken = fresh })).StatusCode);
    }

    [Fact]
    public async Task Logout_All_Revokes_Every_Device()
    {
        using var factory = new FitCycleApiFactory();
        var c = factory.CreateClient();
        var a = (await Json(await Login(c, "Admin123!"))).GetProperty("refreshToken").GetString();
        var me = await Json(await Login(c, "Admin123!"));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", me.GetProperty("accessToken").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/me/logout-all", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/auth/refresh", new { refreshToken = a })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/auth/refresh", new { refreshToken = me.GetProperty("refreshToken").GetString() })).StatusCode);
    }

    [Fact]
    public void Limiter_Unlocks_When_The_Window_Passes()
    {
        var now = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var limiter = new LoginAttemptLimiter(() => now) { MaxFailuresPerAccount = 3, Window = TimeSpan.FromMinutes(15) };
        for (var i = 0; i < 3; i++) limiter.RecordFailure("Paco", "1.2.3.4");
        Assert.NotNull(limiter.GetLockout("paco", "9.9.9.9")); // case-insensitive account key
        now = now.AddMinutes(16);
        Assert.Null(limiter.GetLockout("paco", "9.9.9.9"));
    }

    [Fact]
    public void Limiter_Locks_An_Ip_Spraying_Many_Accounts()
    {
        var limiter = new LoginAttemptLimiter { MaxFailuresPerIp = 4 };
        for (var i = 0; i < 4; i++) limiter.RecordFailure("user" + i, "5.5.5.5");
        Assert.NotNull(limiter.GetLockout("someone-else", "5.5.5.5"));
        Assert.Null(limiter.GetLockout("someone-else", "6.6.6.6"));
    }

    [Fact]
    public void Public_Repo_Jwt_Key_Is_Never_Accepted_And_Generated_Key_Persists()
    {
        Assert.True(JwtKeyStore.IsWeakOrPublic("FitCycle-Dev-Secret-Key-Must-Be-At-Least-32-Bytes-Long!!"));
        Assert.True(JwtKeyStore.IsWeakOrPublic("short"));
        var dir = Path.Combine(Path.GetTempPath(), "fc-jwt-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = JwtKeyStore.LoadOrCreate(dir);
            Assert.False(JwtKeyStore.IsWeakOrPublic(first));
            Assert.Equal(first, JwtKeyStore.LoadOrCreate(dir)); // same key after a restart
        }
        finally { Directory.Delete(dir, true); }
    }
}
