using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>Body-weight exercises: sets carrying "bw" count body weight + added weight in 1RM, records and weekly volume.</summary>
public class BodyweightE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public BodyweightE2ETests(FitCycleApiFactory factory) => _factory = factory;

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
    public async Task Pull_ups_count_body_weight_plus_added_weight()
    {
        var c = await NewUser();
        var when = DateTime.UtcNow.AddMinutes(-5);
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = (int)when.DayOfWeek, startedAt = when.AddMinutes(-30), completedAt = when,
            exercises = new[] { new { exerciseId = 0, exerciseName = "Dominadas", sets = 2, reps = 8, weight = 10m, muscleGroupName = "Espalda",
                setDetails = "[{\"reps\":8,\"weight\":0,\"bw\":80},{\"reps\":5,\"weight\":10,\"bw\":80}]" } },
        });
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());

        var orm = await c.GetFromJsonAsync<JsonElement>("/workouts/one-rm");
        var ex = orm.EnumerateArray().Single(e => e.GetProperty("name").GetString() == "Dominadas");
        var pt = Assert.Single(ex.GetProperty("points").EnumerateArray());
        Assert.Equal(105, pt.GetProperty("e1rm").GetDouble());   // 90 kg × 5 → Epley 105
        Assert.Equal(90, pt.GetProperty("weight").GetDouble());

        // Added weight stays the logged "weight" (prefill and hints keep working on it).
        var last = await c.GetFromJsonAsync<JsonElement>($"/workouts/last-weights/{(int)when.DayOfWeek}");
        Assert.Equal(10m, last.GetProperty("exercises")[0].GetProperty("weight").GetDecimal());

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var week = await c.GetFromJsonAsync<JsonElement>($"/workouts/week-summary?date={today}&tz=UTC");
        Assert.Equal(8 * 80 + 5 * 90, week.GetProperty("week").GetProperty("volume").GetDouble());
    }
}
