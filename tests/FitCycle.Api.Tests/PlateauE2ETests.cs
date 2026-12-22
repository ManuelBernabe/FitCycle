using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api.Endpoints;

namespace FitCycle.Api.Tests;

/// <summary>
/// Plateau warning: stalled (4+ sessions and 3+ weeks without beating the best estimated 1RM)
/// and dropping (last 3 sessions ≥ 7 % below the best), only for lifts trained lately.
/// </summary>
public class PlateauE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public PlateauE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    // One session every 5 days ending today, with the given e1RMs (oldest first).
    private static List<(DateTime, double)> Series(params double[] e1rms) =>
        e1rms.Select((v, i) => (Now.AddDays(-5 * (e1rms.Length - 1 - i)), v)).ToList();

    [Fact]
    public void Progressing_lift_is_fine()
    {
        Assert.Null(WorkoutEndpoints.DetectPlateau(Series(80, 82, 83, 85, 86, 88), Now));
    }

    [Fact]
    public void Stalled_after_four_sessions_and_three_weeks_without_a_new_best()
    {
        var r = WorkoutEndpoints.DetectPlateau(Series(80, 85, 84, 85, 83, 84, 85), Now);
        Assert.NotNull(r);
        Assert.Equal("stalled", r.Status);
        Assert.Equal(5, r.SessionsSinceBest);
        Assert.Equal(25, r.DaysSinceBest);
        Assert.Equal(85, r.Best);

        // Same, but only 3 sessions since the best → not yet.
        Assert.Null(WorkoutEndpoints.DetectPlateau(Series(80, 82, 85, 84, 85, 84), Now));
    }

    [Fact]
    public void Dropping_when_recent_sessions_are_clearly_below_the_best()
    {
        var r = WorkoutEndpoints.DetectPlateau(Series(90, 95, 100, 92, 91, 90), Now);
        Assert.NotNull(r);
        Assert.Equal("dropping", r.Status);
        Assert.Equal(9, r.DropPct);
        Assert.Equal(91, r.RecentAvg);
    }

    [Fact]
    public void Abandoned_or_new_lifts_say_nothing()
    {
        var old = Series(80, 85, 84, 85, 83, 84, 85).Select(p => (p.Item1.AddDays(-30), p.Item2)).ToList();
        Assert.Null(WorkoutEndpoints.DetectPlateau(old, Now));           // last session 30 days ago
        Assert.Null(WorkoutEndpoints.DetectPlateau(Series(85, 84, 85, 84), Now)); // only 4 sessions
    }

    [Fact]
    public async Task Endpoint_lists_the_stalled_lift_only()
    {
        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        var username = "p" + Guid.NewGuid().ToString("N")[..10];
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" })).StatusCode);
        var c = _factory.CreateClient();
        login = await c.PostAsJsonAsync("/auth/login", new { username, password = "Passw0rd!x" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());

        var today = DateTime.UtcNow;
        double[] bench = [60, 64, 63, 64, 62, 63, 64];   // 1×weight: e1RM == weight
        double[] squat = [80, 84, 88, 92, 96, 100, 104];
        for (var i = 0; i < bench.Length; i++)
        {
            var when = today.AddDays(-5 * (bench.Length - 1 - i));
            var res = await c.PostAsJsonAsync("/workouts", new
            {
                day = (int)when.DayOfWeek, startedAt = when.AddMinutes(-50), completedAt = when,
                exercises = new[]
                {
                    new { exerciseId = 1, exerciseName = "Press banca", sets = 1, reps = 1, weight = (decimal)bench[i], muscleGroupName = "Pecho", setDetails = $"[{{\"reps\":1,\"weight\":{bench[i]}}}]" },
                    new { exerciseId = 21, exerciseName = "Sentadilla", sets = 1, reps = 1, weight = (decimal)squat[i], muscleGroupName = "Piernas", setDetails = $"[{{\"reps\":1,\"weight\":{squat[i]}}}]" },
                },
            });
            Assert.True(res.IsSuccessStatusCode);
        }

        var body = await c.GetFromJsonAsync<JsonElement>("/workouts/plateaus");
        var ex = Assert.Single(body.GetProperty("exercises").EnumerateArray());
        Assert.Equal("Press banca", ex.GetProperty("name").GetString());
        Assert.Equal("stalled", ex.GetProperty("status").GetString());
        Assert.Equal(5, ex.GetProperty("sessionsSinceBest").GetInt32());
        Assert.False(body.GetProperty("deloadSuggested").GetBoolean());
    }
}
