using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api.Endpoints;

namespace FitCycle.Api.Tests;

/// <summary>
/// Share a routine by link: snapshot without weights, preview for another user, copy chosen
/// days into their routine, same link when shared again, revoke.
/// </summary>
public class ShareRoutineE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public ShareRoutineE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private async Task<(HttpClient C, string Name)> NewUserAsync()
    {
        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        var username = "s" + Guid.NewGuid().ToString("N")[..10];
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" })).StatusCode);
        var c = _factory.CreateClient();
        login = await c.PostAsJsonAsync("/auth/login", new { username, password = "Passw0rd!x" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        return (c, username);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task<(int GroupId, int Ex1, int Ex2, int Ex3)> CatalogAsync(HttpClient c)
    {
        var groups = await Json(await c.GetAsync("/musclegroups"));
        var groupId = groups[0].GetProperty("id").GetInt32();
        var ex = await Json(await c.GetAsync($"/exercises?muscleGroupId={groupId}"));
        return (groupId, ex[0].GetProperty("id").GetInt32(), ex[1].GetProperty("id").GetInt32(), ex[2].GetProperty("id").GetInt32());
    }

    private static async Task SetMondayAsync(HttpClient c, (int GroupId, int Ex1, int Ex2, int Ex3) cat)
    {
        var r = await c.PutAsJsonAsync("/routines/1", new
        {
            muscleGroupIds = new[] { cat.GroupId },
            exercises = new object[]
            {
                new { exerciseId = cat.Ex1, sets = 2, reps = 8, weight = 60, supersetGroup = 0, notes = "Baja controlado",
                      setDetails = """[{"reps":8,"weight":60,"rir":2},{"reps":6,"weight":65,"tempoNeg":3}]""",
                      alternateExerciseId = cat.Ex3, restSeconds = 150 },
                new { exerciseId = cat.Ex2, sets = 3, reps = 0, weight = 10, supersetGroup = 0, notes = "",
                      setDetails = """[{"reps":0,"weight":10,"secs":45},{"reps":0,"weight":10,"secs":45},{"reps":0,"weight":10,"secs":45}]""" },
            },
            cardioType = "Cinta", cardioMinutes = 10,
        });
        await Json(r);
    }

    [Fact]
    public void Weights_are_stripped_but_the_rest_of_each_set_stays()
    {
        var s = ShareEndpoints.StripWeights("""[{"reps":8,"weight":60,"rir":2},{"reps":0,"weight":10,"secs":45,"grip":"prono"}]""");
        Assert.DoesNotContain("weight", s);
        Assert.Contains("\"rir\":2", s);
        Assert.Contains("\"secs\":45", s);
        Assert.Contains("\"grip\":\"prono\"", s);
        Assert.Equal("", ShareEndpoints.StripWeights("no json"));
        Assert.Equal("", ShareEndpoints.StripWeights(null));
    }

    [Fact]
    public async Task Another_user_previews_and_copies_a_day_without_weights()
    {
        var (owner, ownerName) = await NewUserAsync();
        var cat = await CatalogAsync(owner);
        await SetMondayAsync(owner, cat);

        var code = (await Json(await owner.PostAsJsonAsync("/routines/share", new { day = 1 }))).GetProperty("code").GetString()!;
        Assert.Equal(10, code.Length);

        var (friend, _) = await NewUserAsync();
        var preview = await Json(await friend.GetAsync($"/share/{code}"));
        Assert.Equal(ownerName, preview.GetProperty("owner").GetString());
        Assert.False(preview.GetProperty("isMine").GetBoolean());
        var days = preview.GetProperty("days");
        Assert.Equal(1, days.GetArrayLength());
        Assert.Equal(1, days[0].GetProperty("day").GetInt32());
        var first = days[0].GetProperty("exercises")[0];
        Assert.DoesNotContain("weight", first.GetProperty("setDetails").GetString());
        Assert.Equal("Baja controlado", first.GetProperty("notes").GetString());
        Assert.Equal(cat.Ex3, first.GetProperty("alternateExerciseId").GetInt32());
        Assert.Equal(cat.Ex1, first.GetProperty("exerciseId").GetInt32()); // the main one, whatever week it is

        // Monday of the link → the friend's Wednesday.
        var result = await Json(await friend.PostAsJsonAsync($"/share/{code}/import", new { days = new[] { new { from = 1, to = 3 } } }));
        Assert.Equal(2, result.GetProperty("exercises").GetInt32());

        var wed = await Json(await friend.GetAsync("/routines/3"));
        var exs = wed.GetProperty("exercises");
        Assert.Equal(2, exs.GetArrayLength());
        Assert.Equal(cat.Ex1, exs[0].GetProperty("baseExerciseId").GetInt32()); // exerciseId may be the variant on a "B" week
        Assert.Equal(0m, exs[0].GetProperty("weight").GetDecimal());
        Assert.Equal(150, exs[0].GetProperty("restSeconds").GetInt32());
        Assert.Equal(cat.Ex3, exs[0].GetProperty("alternateExerciseId").GetInt32());
        var sets = JsonDocument.Parse(exs[0].GetProperty("setDetails").GetString()!).RootElement;
        Assert.Equal(6, sets[1].GetProperty("reps").GetInt32());
        Assert.Equal(3, sets[1].GetProperty("tempoNeg").GetInt32());
        Assert.True(!sets[1].TryGetProperty("weight", out var w) || w.GetDecimal() == 0);
        var timed = JsonDocument.Parse(exs[1].GetProperty("setDetails").GetString()!).RootElement;
        Assert.Equal(45, timed[0].GetProperty("secs").GetInt32());
        Assert.Equal("Cinta", wed.GetProperty("cardioType").GetString());

        // The owner sees it was used once.
        var mine = await Json(await owner.GetAsync("/routines/shares"));
        Assert.Equal(1, mine[0].GetProperty("importCount").GetInt32());
        Assert.Equal(2, mine[0].GetProperty("exercises").GetInt32());
    }

    [Fact]
    public async Task Same_routine_gives_the_same_link_and_revoking_ends_it()
    {
        var (owner, ownerName) = await NewUserAsync();
        var cat = await CatalogAsync(owner);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/routines/share", new { day = (int?)null })).StatusCode);
        await SetMondayAsync(owner, cat);

        var a = (await Json(await owner.PostAsJsonAsync("/routines/share", new { day = (int?)null }))).GetProperty("code").GetString();
        var b = await Json(await owner.PostAsJsonAsync("/routines/share", new { day = (int?)null }));
        Assert.Equal(a, b.GetProperty("code").GetString());
        Assert.True(b.GetProperty("reused").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/routines/share", new { day = 2 })).StatusCode); // Tuesday is empty

        var (friend, _) = await NewUserAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await friend.PostAsJsonAsync($"/share/{a}/import",
            new { days = new[] { new { from = 1, to = 3 }, new { from = 1, to = 3 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await friend.PostAsJsonAsync($"/share/{a}/import",
            new { days = new[] { new { from = 5, to = 3 } } })).StatusCode); // Friday isn't in the link

        Assert.Equal(HttpStatusCode.NotFound, (await friend.DeleteAsync($"/routines/shares/{a}")).StatusCode); // not theirs
        await Json(await owner.DeleteAsync($"/routines/shares/{a}"));
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync($"/share/{a}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync("/share/doesnotexist")).StatusCode);
    }
}
