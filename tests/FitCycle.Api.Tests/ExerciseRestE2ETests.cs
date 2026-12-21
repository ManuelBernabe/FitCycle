using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FitCycle.Api.Tests;

/// <summary>Per-exercise rest between sets: saved with the day, returned with the routine, out-of-range dropped.</summary>
public class ExerciseRestE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public ExerciseRestE2ETests(FitCycleApiFactory factory) => _factory = factory;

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
    public async Task Rest_per_exercise_round_trips_and_invalid_values_mean_general_rest()
    {
        var c = await NewUser();
        var save = await c.PutAsJsonAsync("/routines/1", new
        {
            muscleGroupIds = new[] { 1 },
            exercises = new object[]
            {
                new { exerciseId = 1, sets = 3, reps = 8, weight = 60m, restSeconds = 180 },
                new { exerciseId = 2, sets = 3, reps = 10, weight = 20m },                  // general rest
                new { exerciseId = 3, sets = 3, reps = 12, weight = 10m, restSeconds = 5 }, // too short → general
            },
        });
        Assert.True(save.IsSuccessStatusCode, await save.Content.ReadAsStringAsync());

        var day = await c.GetFromJsonAsync<JsonElement>("/routines/1");
        var rests = day.GetProperty("exercises").EnumerateArray()
            .Select(e => e.TryGetProperty("restSeconds", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : (int?)null)
            .ToList();
        Assert.Equal(new int?[] { 180, null, null }, rests);
    }
}
