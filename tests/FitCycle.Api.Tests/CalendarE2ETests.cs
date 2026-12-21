using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>
/// /workouts/calendar feeds the Calendar page and the yearly heatmap. It used to throw on
/// SQLite (a per-session Distinct() needs SQL APPLY) and answer 500 for every request.
/// </summary>
public class CalendarE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public CalendarE2ETests(FitCycleApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Calendar_lists_sessions_in_range_with_exercise_count_and_distinct_groups()
    {
        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        using (var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync()))
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());

        var username = "c" + Guid.NewGuid().ToString("N")[..10];
        await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        var c = _factory.CreateClient();
        login = await c.PostAsJsonAsync("/auth/login", new { username, password = "Passw0rd!x" });
        using (var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync()))
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());

        var when = DateTime.UtcNow.AddDays(-200);
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = (int)when.DayOfWeek, startedAt = when.AddHours(-1), completedAt = when,
            exercises = new[]
            {
                new { exerciseId = 1, exerciseName = "Press banca", sets = 3, reps = 8, weight = 60m, muscleGroupName = "Pecho", setDetails = "" },
                new { exerciseId = 2, exerciseName = "Aperturas", sets = 3, reps = 12, weight = 14m, muscleGroupName = "Pecho", setDetails = "" },
                new { exerciseId = 3, exerciseName = "Fondos", sets = 3, reps = 10, weight = 0m, muscleGroupName = "Tríceps", setDetails = "" },
            },
        });
        Assert.True(res.IsSuccessStatusCode);

        var from = Uri.EscapeDataString(DateTime.UtcNow.AddDays(-371).ToString("O"));
        var to = Uri.EscapeDataString(DateTime.UtcNow.AddDays(1).ToString("O"));
        var cal = await c.GetAsync($"/workouts/calendar?from={from}&to={to}");
        Assert.Equal(HttpStatusCode.OK, cal.StatusCode);
        using var body = JsonDocument.Parse(await cal.Content.ReadAsStringAsync());
        var s = Assert.Single(body.RootElement.GetProperty("sessions").EnumerateArray());
        Assert.Equal(3, s.GetProperty("exerciseCount").GetInt32());
        Assert.Equal(["Pecho", "Tríceps"], s.GetProperty("muscleGroups").EnumerateArray().Select(g => g.GetString()!).ToArray());

        // Default range (last 3 months) excludes it.
        var recent = await c.GetFromJsonAsync<JsonElement>("/workouts/calendar");
        Assert.Empty(recent.GetProperty("sessions").EnumerateArray());
    }
}
