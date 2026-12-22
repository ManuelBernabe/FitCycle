using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>Rep range (double progression): the top round-trips with the day, survives a share link, and must be above the reps.</summary>
public class RepRangeE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public RepRangeE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private async Task<HttpClient> LoginAs(string username, string password)
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/auth/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private async Task<HttpClient> NewUser()
    {
        var admin = await LoginAs("admin", "Admin123!");
        var username = "x" + Guid.NewGuid().ToString("N")[..10];
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return await LoginAs(username, "Passw0rd!x");
    }

    private static List<int?> Tops(JsonElement day) => day.GetProperty("exercises").EnumerateArray()
        .Select(e => e.TryGetProperty("repsMax", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : (int?)null)
        .ToList();

    [Fact]
    public async Task Rep_range_round_trips_and_a_top_not_above_the_reps_means_fixed()
    {
        var c = await NewUser();
        var save = await c.PutAsJsonAsync("/routines/1", new
        {
            muscleGroupIds = new[] { 1 },
            exercises = new object[]
            {
                new { exerciseId = 1, sets = 3, reps = 8, weight = 60m, repsMax = 12 },
                new { exerciseId = 2, sets = 3, reps = 10, weight = 20m },                 // fixed
                new { exerciseId = 3, sets = 3, reps = 12, weight = 10m, repsMax = 12 },   // top == reps → fixed
                new { exerciseId = 4, sets = 3, reps = 12, weight = 10m, repsMax = 8 },    // top below → fixed
            },
        });
        Assert.True(save.IsSuccessStatusCode, await save.Content.ReadAsStringAsync());
        var day = await c.GetFromJsonAsync<JsonElement>("/routines/1");
        Assert.Equal(new int?[] { 12, null, null, null }, Tops(day));

        // A share link carries the range to whoever imports it.
        var share = await c.PostAsJsonAsync("/routines/share", new { day = 1 });
        Assert.True(share.IsSuccessStatusCode, await share.Content.ReadAsStringAsync());
        var code = (await share.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        var other = await NewUser();
        var imp = await other.PostAsJsonAsync($"/share/{code}/import", new { days = new[] { new { from = 1, to = 3 } } });
        Assert.True(imp.IsSuccessStatusCode, await imp.Content.ReadAsStringAsync());
        var copied = await other.GetFromJsonAsync<JsonElement>("/routines/3");
        Assert.Equal(new int?[] { 12, null, null, null }, Tops(copied));
    }
}
