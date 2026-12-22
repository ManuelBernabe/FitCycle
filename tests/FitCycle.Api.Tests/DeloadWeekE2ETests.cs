using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>One-tap deload week: toggles for the current week, and deload workouts stay out of weight prefill and plateaus.</summary>
public class DeloadWeekE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public DeloadWeekE2ETests(FitCycleApiFactory factory) => _factory = factory;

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

    [Fact]
    public async Task Deload_toggles_for_this_week_and_its_workouts_dont_feed_last_weights()
    {
        var c = await NewUser();
        var off = await c.GetFromJsonAsync<JsonElement>("/deload?tz=Europe/Madrid");
        Assert.False(off.GetProperty("active").GetBoolean());

        var on = await (await c.PutAsJsonAsync("/deload", new { active = true, timeZone = "Europe/Madrid" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(on.GetProperty("active").GetBoolean());
        var monday = DateOnly.ParseExact(on.GetProperty("weekStart").GetString()!, "yyyy-MM-dd");
        Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek);
        Assert.Equal(monday.AddDays(6).ToString("yyyy-MM-dd"), on.GetProperty("until").GetString());
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/deload?tz=Europe/Madrid")).GetProperty("active").GetBoolean());

        // A normal session at 100 kg, then a lighter deload one on the same weekday.
        async Task Save(decimal kg, bool deload, int daysAgo)
        {
            var when = DateTime.UtcNow.AddDays(-daysAgo);
            var res = await c.PostAsJsonAsync("/workouts", new
            {
                day = 1, startedAt = when.AddMinutes(-40), completedAt = when, deload,
                exercises = new[] { new { exerciseId = 1, exerciseName = "Press banca", sets = 2, reps = 5, weight = kg, muscleGroupName = "Pecho", setDetails = $"[{{\"reps\":5,\"weight\":{kg}}}]" } },
            });
            Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
        }
        await Save(100m, false, 7);
        await Save(90m, true, 0);

        var last = await c.GetFromJsonAsync<JsonElement>("/workouts/last-weights/1");
        Assert.Equal(100m, last.GetProperty("exercises")[0].GetProperty("weight").GetDecimal());
        var recent = await c.GetFromJsonAsync<JsonElement>("/workouts/recent-exercises");
        Assert.Equal(100m, recent.EnumerateArray().First().GetProperty("weight").GetDecimal());

        var ended = await (await c.PutAsJsonAsync("/deload", new { active = false, timeZone = "Europe/Madrid" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(ended.GetProperty("active").GetBoolean());
        Assert.False((await c.GetFromJsonAsync<JsonElement>("/deload?tz=Europe/Madrid")).GetProperty("active").GetBoolean());
    }
}
