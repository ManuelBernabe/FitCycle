using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>
/// Goals: progress comes from real logs (heaviest set actually lifted / latest measurement),
/// achievement is detected and celebrated once, and goals are private to their owner.
/// Each test uses its own fresh user so the shared admin's data never interferes.
/// </summary>
public class GoalsE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public GoalsE2ETests(FitCycleApiFactory factory) => _factory = factory;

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
        var username = "g" + Guid.NewGuid().ToString("N")[..10];
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return await LoginAs(username, "Passw0rd!x");
    }

    private static async Task LogBench(HttpClient c, params (int reps, double weight)[] sets)
    {
        var now = DateTime.UtcNow;
        var details = JsonSerializer.Serialize(sets.Select(s => new { reps = s.reps, weight = s.weight }));
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = (int)now.DayOfWeek, startedAt = now.AddMinutes(-50), completedAt = now,
            exercises = new[] { new { exerciseId = 1, exerciseName = "Press banca", sets = sets.Length, reps = 8, weight = 60m, muscleGroupName = "Pecho", setDetails = details } },
        });
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> Goal(HttpClient c, int id)
    {
        var list = await c.GetFromJsonAsync<JsonElement>("/goals");
        return list.EnumerateArray().Single(g => g.GetProperty("id").GetInt32() == id);
    }

    private static async Task<int> Create(HttpClient c, object body)
    {
        var res = await c.PostAsJsonAsync("/goals", body);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Lift_goal_tracks_heaviest_real_set_and_celebrates_once()
    {
        var c = await NewUser();
        await LogBench(c, (8, 60), (6, 70), (0, 95)); // a failed 95 kg attempt (0 reps) doesn't count
        var id = await Create(c, new { kind = "lift", exerciseName = "press banca", target = 80 }); // name match is case-insensitive

        var g = await Goal(c, id);
        Assert.Equal(70, g.GetProperty("current").GetDouble());
        Assert.Equal(70, g.GetProperty("startValue").GetDouble());
        Assert.Equal(0.875, g.GetProperty("progress").GetDouble(), 3);
        Assert.Equal(JsonValueKind.Null, g.GetProperty("achievedAt").ValueKind);
        Assert.False(g.GetProperty("celebrate").GetBoolean());

        await LogBench(c, (3, 80));
        g = await Goal(c, id);
        Assert.Equal(1, g.GetProperty("progress").GetDouble());
        Assert.NotEqual(JsonValueKind.Null, g.GetProperty("achievedAt").ValueKind);
        Assert.True(g.GetProperty("celebrate").GetBoolean());
        Assert.False((await Goal(c, id)).GetProperty("celebrate").GetBoolean()); // only once

        // Raising the target re-opens it.
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync($"/goals/{id}", new { target = 100 })).StatusCode);
        g = await Goal(c, id);
        Assert.Equal(JsonValueKind.Null, g.GetProperty("achievedAt").ValueKind);
        Assert.Equal(0.8, g.GetProperty("progress").GetDouble(), 3);

        var opts = await c.GetFromJsonAsync<JsonElement>("/goals/exercise-options");
        Assert.Equal("Press banca", opts.GetProperty("logged")[0].GetString());
        Assert.DoesNotContain(opts.GetProperty("catalog").EnumerateArray(), e => e.GetString() == "Press banca");
    }

    [Fact]
    public async Task Weight_loss_goal_measures_progress_from_the_start_value()
    {
        var c = await NewUser();
        await c.PostAsJsonAsync("/measurements", new { measuredAt = DateTime.UtcNow.AddDays(-10), weight = 85m });
        var id = await Create(c, new { kind = "measure", field = "weight", target = 78, deadline = DateTime.UtcNow.AddDays(60) });

        var g = await Goal(c, id);
        Assert.Equal(85, g.GetProperty("startValue").GetDouble());
        Assert.Equal(0, g.GetProperty("progress").GetDouble());

        await c.PostAsJsonAsync("/measurements", new { measuredAt = DateTime.UtcNow.AddDays(-1), weight = 81.5m, waist = 90m });
        g = await Goal(c, id);
        Assert.Equal(81.5, g.GetProperty("current").GetDouble());
        Assert.Equal(0.5, g.GetProperty("progress").GetDouble(), 3);
        Assert.Equal(JsonValueKind.Null, g.GetProperty("achievedAt").ValueKind);

        // A measurement without weight doesn't hide the latest weight.
        await c.PostAsJsonAsync("/measurements", new { measuredAt = DateTime.UtcNow, waist = 88m });
        Assert.Equal(81.5, (await Goal(c, id)).GetProperty("current").GetDouble());

        await c.PostAsJsonAsync("/measurements", new { measuredAt = DateTime.UtcNow.AddMinutes(1), weight = 77.8m });
        g = await Goal(c, id);
        Assert.True(g.GetProperty("celebrate").GetBoolean());
        Assert.Equal(1, g.GetProperty("progress").GetDouble());
    }

    [Fact]
    public async Task Validation_and_privacy()
    {
        var c = await NewUser();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/goals", new { kind = "dance", target = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/goals", new { kind = "lift", exerciseName = "", target = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/goals", new { kind = "lift", exerciseName = "Remo", target = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/goals", new { kind = "measure", field = "password", target = 10 })).StatusCode);

        // No data yet: the goal exists with no current value and 0 progress.
        var id = await Create(c, new { kind = "measure", field = "bodyFat", target = 15 });
        var g = await Goal(c, id);
        Assert.Equal(JsonValueKind.Null, g.GetProperty("current").ValueKind);
        Assert.Equal(0, g.GetProperty("progress").GetDouble());

        var other = await NewUser();
        Assert.Empty((await other.GetFromJsonAsync<JsonElement>("/goals")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/goals/{id}", new { target = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/goals/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/goals")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/goals/{id}")).StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<JsonElement>("/goals")).EnumerateArray());
    }
}

public class TimedGoalTests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public TimedGoalTests(FitCycleApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Weight_held_in_a_timed_set_counts_for_a_lift_goal()
    {
        var c = _factory.CreateClient();
        var login = await c.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        var name = "Farmer walk " + Guid.NewGuid().ToString("N")[..6];
        var now = DateTime.UtcNow;
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = (int)now.DayOfWeek, startedAt = now.AddMinutes(-30), completedAt = now,
            exercises = new[] { new { exerciseId = 0, exerciseName = name, sets = 1, reps = 0, weight = 32m, muscleGroupName = "", setDetails = "[{\"reps\":0,\"weight\":32,\"secs\":40}]" } },
        });
        Assert.True(res.IsSuccessStatusCode);
        var created = await c.PostAsJsonAsync("/goals", new { kind = "lift", exerciseName = name, target = 40 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();
        var goal = (await c.GetFromJsonAsync<JsonElement>("/goals")).EnumerateArray().Single(g => g.GetProperty("id").GetInt32() == id);
        Assert.Equal(32, goal.GetProperty("current").GetDouble());
        await c.DeleteAsync($"/goals/{id}");
    }
}
