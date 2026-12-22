using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api.Import;

namespace FitCycle.Api.Tests;

/// <summary>
/// Importing history from Strong / Hevy CSV exports: format detection, warm-ups and timer rows
/// left out, pounds → kg, names mapped to the catalog, local times → UTC, preview without
/// saving, and re-importing the same file adds nothing.
/// </summary>
public class WorkoutImportE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public WorkoutImportE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private const string Strong =
        "Date,Workout Name,Duration,Exercise Name,Set Order,Weight,Reps,Distance,Seconds,Notes,Workout Notes,RPE\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Bench Press (Barbell),W,40,10,0,0,,,\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Bench Press (Barbell),1,80,8,0,0,,,8\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Bench Press (Barbell),2,85,5,0,0,\"felt \"\"good\"\"\",,\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Bench Press (Barbell),Rest Timer,0,0,0,90,,,\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Cable Woodchopper,1,20,12,0,0,,,\n" +
        "2024-03-12 18:00:00,\"Push, heavy\",1h 5m,Running,1,0,0,5,1800,,,\n" +
        "2024-03-14 07:30:00,Legs,45m,Squat (Barbell),1,100,5,0,0,,,\n";

    private const string Hevy =
        "\"title\",\"start_time\",\"end_time\",\"description\",\"exercise_title\",\"superset_id\",\"exercise_notes\",\"set_index\",\"set_type\",\"weight_lbs\",\"reps\",\"distance_miles\",\"duration_seconds\",\"rpe\"\n" +
        "\"Pull\",\"26 Mar 2024, 18:01\",\"26 Mar 2024, 19:10\",\"\",\"Lat Pulldown (Cable)\",,\"\",0,\"warmup\",50,12,,,\n" +
        "\"Pull\",\"26 Mar 2024, 18:01\",\"26 Mar 2024, 19:10\",\"\",\"Lat Pulldown (Cable)\",,\"\",1,\"normal\",120,10,,,9\n" +
        "\"Pull\",\"26 Mar 2024, 18:01\",\"26 Mar 2024, 19:10\",\"\",\"Hammer Curl (Dumbbell)\",,\"\",0,\"failure\",30,12,,,\n";

    [Fact]
    public void Parses_strong_export()
    {
        var r = WorkoutCsvImport.Parse(Strong, "kg");
        Assert.Equal("strong", r.Format);
        Assert.Equal(1, r.SkippedWarmups);
        Assert.Equal(2, r.Sessions.Count);
        var push = r.Sessions[0];
        Assert.Equal("Push, heavy", push.Title);
        Assert.Equal(new DateTime(2024, 3, 12, 18, 0, 0), push.StartLocal);
        Assert.Equal(new DateTime(2024, 3, 12, 19, 5, 0), push.EndLocal);
        Assert.Equal(2, push.Exercises.Count); // running (no reps) left out
        var bench = push.Exercises[0];
        Assert.Equal([new ImportedSet(80, 8, 2), new ImportedSet(85, 5, null)], bench.Sets);
        Assert.Equal(45, (r.Sessions[1].EndLocal - r.Sessions[1].StartLocal).TotalMinutes);

        var lb = WorkoutCsvImport.Parse(Strong, "lb");
        Assert.Equal(36.29, lb.Sessions[0].Exercises[0].Sets[0].Weight, 2);
    }

    [Fact]
    public void Parses_hevy_export_in_pounds()
    {
        var r = WorkoutCsvImport.Parse(Hevy);
        Assert.Equal("hevy", r.Format);
        var s = Assert.Single(r.Sessions);
        Assert.Equal(new DateTime(2024, 3, 26, 18, 1, 0), s.StartLocal);
        Assert.Equal(new DateTime(2024, 3, 26, 19, 10, 0), s.EndLocal);
        Assert.Equal(1, r.SkippedWarmups);
        Assert.Equal(54.43, s.Exercises[0].Sets.Single().Weight, 2);
        Assert.Equal(1, s.Exercises[0].Sets.Single().Rir);
    }

    [Fact]
    public void Detects_semicolon_delimiter()
    {
        var r = WorkoutCsvImport.Parse(Strong.Replace(',', ';'));
        Assert.Equal("strong", r.Format);
        Assert.Equal(2, r.Sessions.Count);
        Assert.Equal(85, r.Sessions[0].Exercises[0].Sets[1].Weight);
    }

    [Fact]
    public void Maps_names_to_the_catalog()
    {
        var catalog = new[] { "Press banca", "Curl martillo", "Jalón al pecho", "Mi ejercicio" };
        Assert.Equal("Press banca", ExerciseNameMatcher.Match("Bench Press (Barbell)", catalog));
        Assert.Equal("Curl martillo", ExerciseNameMatcher.Match("Hammer Curl (Dumbbell)", catalog));
        Assert.Equal("Jalón al pecho", ExerciseNameMatcher.Match("Lat Pulldown (Cable)", catalog));
        Assert.Equal("Mi ejercicio", ExerciseNameMatcher.Match("mi  EJERCICIO", catalog));
        Assert.Equal("Curl con mancuernas", ExerciseNameMatcher.Match("Bicep Curl (Dumbbell)", catalog));
        Assert.Equal("Remo con mancuerna", ExerciseNameMatcher.Match("Bent Over Row (Dumbbell)", catalog));
        Assert.Null(ExerciseNameMatcher.Match("Cable Woodchopper", catalog));
        Assert.Equal("Pecho", ExerciseNameMatcher.GuessGroup("Decline Bench Press (Smith Machine)"));
        Assert.Equal("Piernas", ExerciseNameMatcher.GuessGroup("Standing Calf Raise"));
    }

    [Fact]
    public void Rejects_unknown_files()
    {
        Assert.Throws<FormatException>(() => WorkoutCsvImport.Parse("a,b,c\n1,2,3\n"));
        Assert.Throws<FormatException>(() => WorkoutCsvImport.Parse(""));
    }

    private async Task<HttpClient> NewUser()
    {
        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        var username = "i" + Guid.NewGuid().ToString("N")[..10];
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var c = _factory.CreateClient();
        login = await c.PostAsJsonAsync("/auth/login", new { username, password = "Passw0rd!x" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement.GetProperty("accessToken").GetString());
        return c;
    }

    private static async Task<JsonElement> Import(HttpClient c, string csv, bool dryRun, string unit = "kg")
    {
        var res = await c.PostAsJsonAsync("/workouts/import", new { csv, unit, timeZone = "Europe/Madrid", dryRun });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Preview_then_import_then_reimport_adds_nothing()
    {
        var c = await NewUser();

        var preview = await Import(c, Strong, dryRun: true);
        Assert.Equal("strong", preview.GetProperty("format").GetString());
        Assert.False(preview.GetProperty("imported").GetBoolean());
        Assert.Equal(2, preview.GetProperty("sessions").GetInt32());
        Assert.Equal(4, preview.GetProperty("sets").GetInt32());
        Assert.Equal("Cable Woodchopper", Assert.Single(preview.GetProperty("unmatched").EnumerateArray()).GetString());
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>("/workouts")).GetArrayLength());

        var done = await Import(c, Strong, dryRun: false);
        Assert.True(done.GetProperty("imported").GetBoolean());
        Assert.Equal(2, done.GetProperty("sessions").GetInt32());

        var workouts = await c.GetFromJsonAsync<JsonElement>("/workouts");
        Assert.Equal(2, workouts.GetArrayLength());
        var push = workouts.EnumerateArray().Single(w => w.GetProperty("exerciseLogs").GetArrayLength() == 2);
        Assert.Equal(new DateTime(2024, 3, 12, 17, 0, 0), push.GetProperty("startedAt").GetDateTime()); // Madrid CET = UTC+1
        Assert.Equal((int)DayOfWeek.Tuesday, push.GetProperty("day").GetInt32());
        var bench = push.GetProperty("exerciseLogs")[0];
        Assert.Equal("Press banca", bench.GetProperty("exerciseName").GetString());
        Assert.Equal(1, bench.GetProperty("exerciseId").GetInt32());
        Assert.Equal("Pecho", bench.GetProperty("muscleGroupName").GetString());
        Assert.Equal(85, bench.GetProperty("weight").GetDecimal());

        // The imported history feeds the 1RM chart under the catalog name.
        var orm = await c.GetFromJsonAsync<JsonElement>("/workouts/one-rm");
        Assert.Contains(orm.EnumerateArray(), e => e.GetProperty("name").GetString() == "Press banca");

        var again = await Import(c, Strong, dryRun: false);
        Assert.Equal(0, again.GetProperty("sessions").GetInt32());
        Assert.Equal(2, again.GetProperty("duplicates").GetInt32());
        Assert.Equal(2, (await c.GetFromJsonAsync<JsonElement>("/workouts")).GetArrayLength());
    }

    [Fact]
    public async Task Unknown_file_is_a_bad_request_and_import_needs_login()
    {
        var c = await NewUser();
        var res = await c.PostAsJsonAsync("/workouts/import", new { csv = "foo,bar\n1,2\n", dryRun = true });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("unknown_format", await res.Content.ReadAsStringAsync());

        var anon = _factory.CreateClient();
        res = await anon.PostAsJsonAsync("/workouts/import", new { csv = Strong, dryRun = true });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
