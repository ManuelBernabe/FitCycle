using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api.Endpoints;

namespace FitCycle.Api.Tests;

/// <summary>
/// Estimated 1RM chart data: one point per session from the best set (Epley), grouped by
/// exercise name, bodyweight-only and very-high-rep sets left out, private to each user.
/// </summary>
public class OneRmE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public OneRmE2ETests(FitCycleApiFactory factory) => _factory = factory;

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
        var username = "r" + Guid.NewGuid().ToString("N")[..10];
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return await LoginAs(username, "Passw0rd!x");
    }

    private static async Task Log(HttpClient c, DateTime when, int exerciseId, string name, params (int reps, double weight)[] sets)
    {
        var details = JsonSerializer.Serialize(sets.Select(s => new { reps = s.reps, weight = s.weight }));
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = (int)when.DayOfWeek, startedAt = when.AddMinutes(-50), completedAt = when,
            exercises = new[] { new { exerciseId, exerciseName = name, sets = sets.Length, reps = sets[0].reps, weight = (decimal)sets.Max(s => s.weight), muscleGroupName = "Pecho", setDetails = details } },
        });
        Assert.True(res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Epley_matches_the_formula()
    {
        Assert.Equal(100, WorkoutEndpoints.Epley(100, 1));
        Assert.Equal(80, WorkoutEndpoints.Epley(60, 10));
        Assert.Equal((93.3, 70.0, 10), WorkoutEndpoints.BestSetOneRm("[{\"reps\":10,\"weight\":\"70\"},{\"reps\":3,\"weight\":80}]", 0, 0));
        Assert.Null(WorkoutEndpoints.BestSetOneRm("[{\"reps\":20,\"weight\":40},{\"reps\":0,\"weight\":100}]", 0, 0));
        Assert.Equal((60.0, 60.0, 1), WorkoutEndpoints.BestSetOneRm("", 1, 60));
    }

    [Fact]
    public async Task One_point_per_session_from_the_best_set_grouped_by_name()
    {
        var c = await NewUser();
        var now = DateTime.UtcNow;
        await Log(c, now.AddDays(-14), 1, "Press banca", (10, 60), (8, 65));   // best set 8×65 → 82.3 (10×60 → 80)
        await Log(c, now.AddDays(-7), 99, "press banca", (5, 75), (20, 50));   // renamed id, same name; 20-rep set ignored
        await Log(c, now, 1, "Press banca", (3, 85));
        await Log(c, now, 2, "Dominadas", (10, 0));                            // bodyweight only → not listed

        var list = await c.GetFromJsonAsync<JsonElement>("/workouts/one-rm");
        var ex = Assert.Single(list.EnumerateArray());
        Assert.Equal("Press banca", ex.GetProperty("name").GetString());
        var pts = ex.GetProperty("points").EnumerateArray().ToList();
        Assert.Equal(3, pts.Count);
        Assert.Equal(82.3, pts[0].GetProperty("e1rm").GetDouble());
        Assert.Equal(65, pts[0].GetProperty("weight").GetDouble());
        Assert.Equal(8, pts[0].GetProperty("reps").GetInt32());
        Assert.Equal(87.5, pts[1].GetProperty("e1rm").GetDouble());
        Assert.Equal(93.5, pts[2].GetProperty("e1rm").GetDouble());

        // Records by reps: heaviest weight done for AT LEAST N reps, all sets counted
        // (the 20-rep set is out of the 1RM curve but still the 12-rep record).
        var rec = ex.GetProperty("records").EnumerateArray()
            .ToDictionary(r => r.GetProperty("reps").GetInt32(), r => (r.GetProperty("weight").GetDouble(), r.GetProperty("actualReps").GetInt32()));
        Assert.Equal((85.0, 3), rec[1]);
        Assert.Equal((85.0, 3), rec[3]);
        Assert.Equal((75.0, 5), rec[5]);
        Assert.Equal((65.0, 8), rec[8]);
        Assert.Equal((60.0, 10), rec[10]);
        Assert.Equal((50.0, 20), rec[12]);

        var other = await NewUser();
        var empty = await other.GetFromJsonAsync<JsonElement>("/workouts/one-rm");
        Assert.Equal(0, empty.GetArrayLength());
    }
}

/// <summary>
/// last-weights: exercises missing from the same-weekday session fall back to their latest
/// log from any day (so weight prefill and the progression hint work after a day change or
/// an import), while exercises the same-weekday session has are not repeated.
/// </summary>
public class LastWeightsFallbackE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public LastWeightsFallbackE2ETests(FitCycleApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Latest_log_from_any_day_fills_the_gaps()
    {
        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        var username = "w" + Guid.NewGuid().ToString("N")[..10];
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" })).StatusCode);
        var c = _factory.CreateClient();
        login = await c.PostAsJsonAsync("/auth/login", new { username, password = "Passw0rd!x" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());

        async Task Log(DateTime when, string name, double w)
        {
            var res = await c.PostAsJsonAsync("/workouts", new
            {
                day = (int)DayOfWeek.Monday, startedAt = when.AddMinutes(-40), completedAt = when,
                exercises = new[] { new { exerciseId = 0, exerciseName = name, sets = 1, reps = 5, weight = (decimal)w, muscleGroupName = "", setDetails = $"[{{\"reps\":5,\"weight\":{w}}}]" } },
            });
            Assert.True(res.IsSuccessStatusCode);
        }
        var now = DateTime.UtcNow;
        await Log(now.AddDays(-20), "Sentadilla", 90);
        await Log(now.AddDays(-10), "Sentadilla", 95);   // latest squat
        await Log(now.AddDays(-5), "Press banca", 70);   // Monday session = latest Monday

        // Ask for Monday: the latest Monday session only has the bench; squat comes from fallback.
        var body = await c.GetFromJsonAsync<JsonElement>($"/workouts/last-weights/{(int)DayOfWeek.Monday}");
        Assert.Equal("Press banca", Assert.Single(body.GetProperty("exercises").EnumerateArray()).GetProperty("name").GetString());
        var fb = Assert.Single(body.GetProperty("latestByExercise").EnumerateArray());
        Assert.Equal("Sentadilla", fb.GetProperty("name").GetString());
        Assert.Equal(95, fb.GetProperty("weight").GetDecimal());

        // A day with no session at all still gets every exercise's latest log.
        body = await c.GetFromJsonAsync<JsonElement>($"/workouts/last-weights/{(int)DayOfWeek.Friday}");
        Assert.Equal(0, body.GetProperty("exercises").GetArrayLength());
        Assert.Equal(2, body.GetProperty("latestByExercise").GetArrayLength());
    }
}

public class TimedSetTests
{
    [Fact]
    public void Timed_sets_stay_out_of_1rm_and_read_well_on_the_watch()
    {
        Assert.Null(FitCycle.Api.Endpoints.WorkoutEndpoints.BestSetOneRm("[{\"reps\":0,\"weight\":24,\"secs\":60}]", 0, 24));
        Assert.Equal("45 s", FitCycle.Infrastructure.Services.WatchSessionStore.FormatSecs(45));
        Assert.Equal("1:30", FitCycle.Infrastructure.Services.WatchSessionStore.FormatSecs(90));
    }
}
