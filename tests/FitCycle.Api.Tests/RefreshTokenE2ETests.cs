using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>
/// E2E tests for session refresh. The PWA used to drop to #login "every now and then":
/// a single refresh token per user meant that a second device's login, or two requests
/// refreshing in parallel, invalidated the other session. Tokens are now per device and a
/// rotated token keeps working for a short grace window.
/// </summary>
public class RefreshTokenE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;

    public RefreshTokenE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private async Task<string> LoginRefreshToken(HttpClient client)
    {
        var res = await client.PostAsJsonAsync("/auth/login",
            new { username = "admin", password = "Admin123!" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("refreshToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> Refresh(HttpClient client, string refreshToken) =>
        await client.PostAsJsonAsync("/auth/refresh", new { refreshToken });

    private static async Task<string> NewRefreshToken(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("refreshToken").GetString()!;
    }

    [Fact]
    public async Task Login_On_Second_Device_Does_Not_Invalidate_First()
    {
        var client = _factory.CreateClient();
        var phone = await LoginRefreshToken(client);
        var laptop = await LoginRefreshToken(client);

        await NewRefreshToken(await Refresh(client, phone));
        await NewRefreshToken(await Refresh(client, laptop));
    }

    [Fact]
    public async Task Parallel_Refresh_With_Same_Token_All_Succeed()
    {
        var client = _factory.CreateClient();
        var token = await LoginRefreshToken(client);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Refresh(client, token)));
        foreach (var res in results)
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Rotated_Token_Chain_Keeps_Working()
    {
        var client = _factory.CreateClient();
        var token = await LoginRefreshToken(client);

        var second = await NewRefreshToken(await Refresh(client, token));
        // Client lost the response (iOS suspended the app) and retries with the old token:
        // still accepted inside the grace window.
        var third = await NewRefreshToken(await Refresh(client, token));
        await NewRefreshToken(await Refresh(client, second));
        await NewRefreshToken(await Refresh(client, third));
    }

    [Fact]
    public async Task Unknown_Token_Is_Rejected()
    {
        var client = _factory.CreateClient();
        var res = await Refresh(client, "not-a-real-token");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
