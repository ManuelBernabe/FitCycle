using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Api.Push;
using FitCycle.Api.Summaries;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Entities;

namespace FitCycle.Api.Tests;

/// <summary>Weekly summary: totals vs the week before, records, groups, streak, Sunday push.</summary>
public class WeeklySummaryTests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public WeeklySummaryTests(FitCycleApiFactory factory) => _factory = factory;

    private static readonly TimeZoneInfo Madrid = WorkoutReminderService.FindZone("Europe/Madrid")!;
    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static WorkoutSession Session(DateTime completedUtc, int minutes, params (string Name, string Group, double W, int R, int Sets)[] logs) => new()
    {
        StartedAt = completedUtc.AddMinutes(-minutes),
        CompletedAt = completedUtc,
        ExerciseLogs = logs.Select(l => new WorkoutExerciseLog
        {
            ExerciseName = l.Name, MuscleGroupName = l.Group, Sets = l.Sets, Reps = l.R, Weight = (decimal)l.W,
            SetDetails = JsonSerializer.Serialize(Enumerable.Repeat(new { reps = l.R, weight = l.W }, l.Sets)),
        }).ToList(),
    };

    // 18:00 Madrid (17:00 UTC) on the given day.
    private static DateTime At(DateOnly d) => d.ToDateTime(new TimeOnly(17, 0), DateTimeKind.Utc);

    [Fact]
    public void Totals_records_groups_and_streak()
    {
        var sessions = new List<WorkoutSession>
        {
            Session(At(Monday.AddDays(-14)), 60, ("Press banca", "Pecho", 80, 5, 3)),
            Session(At(Monday.AddDays(-7)), 60, ("Press banca", "Pecho", 80, 5, 3)),
            Session(At(Monday.AddDays(-5)), 45, ("Press banca", "Pecho", 80, 5, 3)),
            // This week: Monday and Wednesday.
            Session(At(Monday), 70, ("Press banca", "Pecho", 85, 5, 4), ("Sentadilla", "Piernas", 100, 5, 3)),
            Session(At(Monday.AddDays(2)), 400, ("Press banca", "Pecho", 70, 8, 3)), // left open: counts 4 h
        };

        var r = WeeklySummary.Build(sessions, Madrid, Monday, plannedDays: 3, today: Monday.AddDays(6));

        Assert.Equal("2026-12-14", r.WeekStart);
        Assert.Equal("2026-12-20", r.WeekEnd);
        Assert.True(r.IsCurrent);
        Assert.Equal(2, r.Week.Workouts);
        Assert.Equal(10, r.Week.Sets);
        Assert.Equal(85 * 5 * 4 + 100 * 5 * 3 + 70 * 8 * 3, r.Week.Volume);
        Assert.Equal(70 + 240, r.Week.Minutes);
        Assert.Equal(2, r.Previous.Workouts);
        Assert.Equal(6, r.Previous.Sets);
        Assert.Equal([true, false, true, false, false, false, false], r.Days);

        // Bench beat its best; squat is new, so not a record.
        var rec = Assert.Single(r.Records);
        Assert.Equal("Press banca", rec.Name);
        Assert.Equal(WorkoutEndpointsEpley(85, 5), rec.E1rm);
        Assert.Equal(WorkoutEndpointsEpley(80, 5), rec.Previous);

        Assert.Equal("Pecho", r.Groups[0].Name);
        Assert.Equal(7, r.Groups[0].Sets);
        Assert.Equal(3, r.StreakWeeks);

        // On Tuesday the week before is only counted up to its Tuesday (its Wednesday is left out).
        var midweek = WeeklySummary.Build(sessions, Madrid, Monday, 3, today: Monday.AddDays(1));
        Assert.Equal(1, midweek.Previous.Workouts);
    }

    private static double WorkoutEndpointsEpley(double w, int r) => FitCycle.Api.Endpoints.WorkoutEndpoints.Epley(w, r);

    [Fact]
    public void Weeks_follow_the_local_time_zone()
    {
        // Sunday 23:30 in Madrid is 22:30 UTC → this week; Monday 00:30 Madrid (Sunday 23:30 UTC) → next.
        var sunday = Monday.AddDays(6);
        var sessions = new List<WorkoutSession>
        {
            Session(sunday.ToDateTime(new TimeOnly(22, 30), DateTimeKind.Utc), 30, ("Plancha", "Abdominales", 0, 1, 2)),
            Session(sunday.ToDateTime(new TimeOnly(23, 30), DateTimeKind.Utc), 30, ("Plancha", "Abdominales", 0, 1, 2)),
        };
        var r = WeeklySummary.Build(sessions, Madrid, Monday, 0, Monday.AddDays(20));
        Assert.Equal(1, r.Week.Workouts);
        Assert.True(r.Days[6]);
        Assert.False(r.IsCurrent);
        Assert.Equal(0, r.Week.Volume); // no weight → no volume
    }

    [Fact]
    public void Streak_while_the_current_week_is_still_empty_counts_the_weeks_before()
    {
        var sessions = new List<WorkoutSession>
        {
            Session(At(Monday.AddDays(-14)), 60, ("Press banca", "Pecho", 80, 5, 3)),
            Session(At(Monday.AddDays(-7)), 60, ("Press banca", "Pecho", 80, 5, 3)),
        };
        Assert.Equal(2, WeeklySummary.Build(sessions, Madrid, Monday, 3, Monday.AddDays(1)).StreakWeeks);
        Assert.Equal(0, WeeklySummary.Build(sessions, Madrid, Monday, 3, Monday.AddDays(30)).StreakWeeks); // past week, empty
    }

    [Fact]
    public void Sunday_push_is_due_from_eight_pm_once_a_week()
    {
        var r = new WorkoutReminderEntity { WeeklyEnabled = true, TimeZone = "Europe/Madrid" };
        var sunday = Monday.AddDays(6);
        // Madrid is UTC+1 in December.
        Assert.Null(WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(18, 59), DateTimeKind.Utc), r));
        Assert.Equal(Monday, WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(19, 0), DateTimeKind.Utc), r));
        Assert.Equal(Monday, WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(22, 50), DateTimeKind.Utc), r));
        Assert.Null(WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(23, 10), DateTimeKind.Utc), r)); // Monday in Madrid
        Assert.Null(WorkoutReminderService.WeeklyDue(Monday.AddDays(5).ToDateTime(new TimeOnly(20, 0), DateTimeKind.Utc), r)); // Saturday

        r.WeeklyLastWeek = "2026-12-14";
        Assert.Null(WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(19, 30), DateTimeKind.Utc), r));
        r.WeeklyEnabled = false;
        r.WeeklyLastWeek = null;
        Assert.Null(WorkoutReminderService.WeeklyDue(sunday.ToDateTime(new TimeOnly(19, 30), DateTimeKind.Utc), r));
    }

    [Fact]
    public void Push_text()
    {
        var full = new WeeklySummary.Result("2026-12-14", "2026-12-20", true, 4,
            new WeeklySummary.Totals(3, 62, 12400, 180), new WeeklySummary.Totals(2, 40, 9000, 120),
            new bool[7], [new("Press banca", 99, 93, 85, 5), new("Sentadilla", 130, 120, 110, 5)], [], 4);
        var es = JsonDocument.Parse(WeeklySummary.BuildPushPayload("es", full)).RootElement;
        Assert.Equal("Tu semana: 3 de 4 entrenos", es.GetProperty("title").GetString());
        Assert.Equal("62 series · 12.400 kg · 2 récords. Toca para ver el resumen.", es.GetProperty("body").GetString());
        Assert.Equal("/#week/2026-12-14", es.GetProperty("url").GetString());

        var en = JsonDocument.Parse(WeeklySummary.BuildPushPayload("en", full with { Planned = 0, Records = [] })).RootElement;
        Assert.Equal("Your week: 3 workouts", en.GetProperty("title").GetString());
        Assert.Equal("62 sets · 12,400 kg. Tap to see your summary.", en.GetProperty("body").GetString());

        var none = JsonDocument.Parse(WeeklySummary.BuildPushPayload("es", full with { Week = new(0, 0, 0, 0) })).RootElement;
        Assert.Equal("Tu semana", none.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Endpoint_and_weekly_push_setting()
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

        var when = new DateTime(2026, 12, 16, 17, 0, 0, DateTimeKind.Utc); // Wednesday
        var res = await c.PostAsJsonAsync("/workouts", new
        {
            day = 3, startedAt = when.AddMinutes(-50), completedAt = when,
            exercises = new[] { new { exerciseId = 1, exerciseName = "Press banca", sets = 2, reps = 5, weight = 80m, muscleGroupName = "Pecho", setDetails = "[{\"reps\":5,\"weight\":80},{\"reps\":5,\"weight\":80}]" } },
        });
        Assert.True(res.IsSuccessStatusCode);

        var w = await c.GetFromJsonAsync<JsonElement>("/workouts/week-summary?date=2026-12-18&tz=Europe/Madrid");
        Assert.Equal("2026-12-14", w.GetProperty("weekStart").GetString());
        Assert.Equal(1, w.GetProperty("week").GetProperty("workouts").GetInt32());
        Assert.Equal(2, w.GetProperty("week").GetProperty("sets").GetInt32());
        Assert.Equal(800, w.GetProperty("week").GetProperty("volume").GetDouble());
        Assert.Equal(50, w.GetProperty("week").GetProperty("minutes").GetInt32());
        Assert.True(w.GetProperty("days")[2].GetBoolean());

        // The exercise picker's "recent" list: last sets of what was trained lately.
        var recent = await c.GetFromJsonAsync<JsonElement>("/workouts/recent-exercises");
        var bench = Assert.Single(recent.EnumerateArray());
        Assert.Equal("Press banca", bench.GetProperty("name").GetString());
        Assert.Equal("Pecho", bench.GetProperty("muscleGroupName").GetString());
        Assert.Contains("\"weight\":80", bench.GetProperty("setDetails").GetString());

        Assert.False((await c.GetFromJsonAsync<JsonElement>("/push/weekly")).GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/push/weekly", new { enabled = true, timeZone = "Nowhere/City", lang = "es" })).StatusCode);
        Assert.True((await c.PutAsJsonAsync("/push/weekly", new { enabled = true, timeZone = "Europe/Madrid", lang = "es" })).IsSuccessStatusCode);
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/push/weekly")).GetProperty("enabled").GetBoolean());
        // The daily reminder stays off.
        Assert.False((await c.GetFromJsonAsync<JsonElement>("/push/reminder")).GetProperty("enabled").GetBoolean());
    }
}
