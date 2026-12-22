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

        var other = await NewUser();
        var empty = await other.GetFromJsonAsync<JsonElement>("/workouts/one-rm");
        Assert.Equal(0, empty.GetArrayLength());
    }
}
