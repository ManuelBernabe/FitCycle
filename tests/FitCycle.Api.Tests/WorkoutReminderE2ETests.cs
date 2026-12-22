using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FitCycle.Api.Push;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitCycle.Api.Tests;

/// <summary>
/// Daily workout reminder: settings round-trip and validation, and the send rules
/// (local time + time zone, training days only, not after a workout, once per day).
/// </summary>
public class WorkoutReminderE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;
    public WorkoutReminderE2ETests(FitCycleApiFactory factory) => _factory = factory;

    private sealed class FakeSender : IPushSender
    {
        public readonly ConcurrentQueue<(string Endpoint, string Payload, int Ttl)> Sent = new();
        public Task<PushResult> SendAsync(PushSubscriptionEntity sub, string payloadJson, int ttlSeconds, CancellationToken ct)
        {
            Sent.Enqueue((sub.Endpoint, payloadJson, ttlSeconds));
            return Task.FromResult(PushResult.Sent);
        }
    }

    private static async Task<HttpClient> LoginAs(HttpClient client, string username, string password)
    {
        var res = await client.PostAsJsonAsync("/auth/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<(HttpClient Client, string Username)> NewUser(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app)
    {
        var admin = await LoginAs(app.CreateClient(), "admin", "Admin123!");
        var username = "r" + Guid.NewGuid().ToString("N")[..10];
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password = "Passw0rd!x", role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await LoginAs(app.CreateClient(), username, "Passw0rd!x"), username);
    }

    private static async Task Subscribe(HttpClient c, string endpoint)
    {
        using var ua = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var p256dh = WebPushCrypto.B64Url(WebPushCrypto.PublicPoint(ua.ExportParameters(false)));
        var auth = WebPushCrypto.B64Url(RandomNumberGenerator.GetBytes(16));
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/push/subscribe", new { endpoint, p256dh, auth })).StatusCode);
    }

    [Fact]
    public async Task Weekly_summary_goes_out_on_sunday_evening_once()
    {
        var fake = new FakeSender();
        using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPushSender>(fake)));
        var (c, _) = await NewUser(app);
        var endpoint = "https://web.push.apple.com/week-" + Guid.NewGuid().ToString("N");
        await Subscribe(c, endpoint);

        // Wednesday 9 Jan 2030, 18:00 Madrid: one workout that week.
        var wed = new DateTime(2030, 1, 9, 17, 0, 0, DateTimeKind.Utc);
        Assert.True((await c.PostAsJsonAsync("/workouts", new
        {
            day = 3, startedAt = wed.AddMinutes(-45), completedAt = wed,
            exercises = new[] { new { exerciseId = 1, exerciseName = "Press banca", sets = 3, reps = 8, weight = 60m, muscleGroupName = "Pecho", setDetails = "" } },
        })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/push/weekly", new { enabled = true, timeZone = "Europe/Madrid", lang = "es" })).StatusCode);

        var svc = app.Services.GetRequiredService<WorkoutReminderService>();
        var sunday = new DateTime(2030, 1, 13, 0, 0, 0, DateTimeKind.Utc);
        int Mine() => fake.Sent.Count(s => s.Endpoint == endpoint);

        await svc.RunOnceAsync(sunday.AddHours(18).AddMinutes(55), default); // 19:55 local
        Assert.Equal(0, Mine());
        await svc.RunOnceAsync(sunday.AddHours(19).AddMinutes(1), default);  // 20:01 local
        Assert.Equal(1, Mine());
        using (var doc = JsonDocument.Parse(fake.Sent.Last(s => s.Endpoint == endpoint).Payload))
        {
            Assert.Equal("Tu semana: 1 entreno", doc.RootElement.GetProperty("title").GetString());
            Assert.StartsWith("3 series · 1.440 kg.", doc.RootElement.GetProperty("body").GetString());
            Assert.Equal("/#week/2030-01-07", doc.RootElement.GetProperty("url").GetString());
        }
        await svc.RunOnceAsync(sunday.AddHours(21), default); // later that evening: once is enough
        Assert.Equal(1, Mine());
        // The daily reminder is off: nothing on Monday morning.
        await svc.RunOnceAsync(sunday.AddDays(1).AddHours(17), default);
        Assert.Equal(1, Mine());
    }

    [Fact]
    public async Task Settings_round_trip_and_validation()
    {
        using var app = _factory.WithWebHostBuilder(_ => { });
        var (c, _) = await NewUser(app);

        var def = await c.GetFromJsonAsync<JsonElement>("/push/reminder");
        Assert.False(def.GetProperty("enabled").GetBoolean());
        Assert.Equal("18:00", def.GetProperty("time").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/push/reminder", new { enabled = true, time = "25:00", timeZone = "Europe/Madrid" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/push/reminder", new { enabled = true, time = "7:5", timeZone = "Europe/Madrid" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/push/reminder", new { enabled = true, time = "07:30", timeZone = "Mars/Olympus" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/push/reminder", new { enabled = true, time = "07:30", timeZone = "Europe/Madrid", lang = "es" })).StatusCode);
        var saved = await c.GetFromJsonAsync<JsonElement>("/push/reminder");
        Assert.True(saved.GetProperty("enabled").GetBoolean());
        Assert.Equal("07:30", saved.GetProperty("time").GetString());
        Assert.Equal("Europe/Madrid", saved.GetProperty("timeZone").GetString());

        var anon = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/push/reminder")).StatusCode);
    }

    [Fact]
    public async Task Sends_on_training_days_at_local_time_once_and_not_after_a_workout()
    {
        var fake = new FakeSender();
        using var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPushSender>(fake)));
        var (c, username) = await NewUser(app);
        var endpoint = "https://web.push.apple.com/rem-" + Guid.NewGuid().ToString("N");
        await Subscribe(c, endpoint);

        // Monday routine: Pecho with one 4-set exercise. Tuesday: nothing (rest day).
        int userId;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FitCycleDbContext>();
            userId = (await db.Users.FirstAsync(u => u.Username == username)).Id;
            var pecho = await db.MuscleGroups.FirstAsync(m => m.Name == "Pecho");
            var exercise = await db.Exercises.FirstAsync(e => e.MuscleGroupId == pecho.Id);
            db.DayMuscleGroups.Add(new DayMuscleGroupEntity { UserId = userId, Day = DayOfWeek.Monday, MuscleGroupId = pecho.Id });
            db.DayExercises.Add(new DayExerciseEntity { UserId = userId, Day = DayOfWeek.Monday, ExerciseId = exercise.Id, Sets = 4, Reps = 8 });
            await db.SaveChangesAsync();
        }

        // 07:00 in Madrid = 06:00 UTC in January (UTC+1).
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/push/reminder", new { enabled = true, time = "07:00", timeZone = "Europe/Madrid", lang = "es" })).StatusCode);
        var svc = app.Services.GetRequiredService<WorkoutReminderService>();
        var monday = new DateTime(2030, 1, 7, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(DayOfWeek.Monday, monday.DayOfWeek);
        int Mine() => fake.Sent.Count(s => s.Endpoint == endpoint);

        await svc.RunOnceAsync(monday.AddHours(5).AddMinutes(59), default); // 06:59 local: too early
        Assert.Equal(0, Mine());

        await svc.RunOnceAsync(monday.AddHours(6).AddMinutes(1), default); // 07:01 local
        Assert.Equal(1, Mine());
        var sent = fake.Sent.Last(s => s.Endpoint == endpoint);
        using (var doc = JsonDocument.Parse(sent.Payload))
        {
            Assert.Equal("Hoy toca Pecho", doc.RootElement.GetProperty("title").GetString());
            Assert.Contains("1 ejercicios · 4 series", doc.RootElement.GetProperty("body").GetString());
            Assert.Equal("/#home", doc.RootElement.GetProperty("url").GetString());
        }
        Assert.True(sent.Ttl > 120, "a reminder may wait for the phone longer than a rest notice");

        await svc.RunOnceAsync(monday.AddHours(6).AddMinutes(30), default); // same day again: nothing
        Assert.Equal(1, Mine());

        await svc.RunOnceAsync(monday.AddDays(1).AddHours(6).AddMinutes(5), default); // Tuesday: rest day
        Assert.Equal(1, Mine());

        // Next Monday, already trained at 06:00 local before the reminder: stays quiet.
        var nextMonday = monday.AddDays(7);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FitCycleDbContext>();
            db.WorkoutSessions.Add(new WorkoutSession { UserId = userId, Day = DayOfWeek.Monday, StartedAt = nextMonday.AddHours(4), CompletedAt = nextMonday.AddHours(5) });
            await db.SaveChangesAsync();
        }
        await svc.RunOnceAsync(nextMonday.AddHours(6).AddMinutes(5), default);
        Assert.Equal(1, Mine());

        // Turning it off stops it.
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/push/reminder", new { enabled = false, time = "07:00", timeZone = "Europe/Madrid" })).StatusCode);
        await svc.RunOnceAsync(monday.AddDays(14).AddHours(6).AddMinutes(5), default);
        Assert.Equal(1, Mine());
    }

    [Fact]
    public void Due_rules_cover_time_zone_late_window_and_bad_settings()
    {
        var r = new WorkoutReminderEntity { Enabled = true, Time = "19:30", TimeZone = "America/New_York" };
        var july = new DateTime(2030, 7, 1, 0, 0, 0, DateTimeKind.Utc); // New York is UTC-4 in summer
        Assert.Null(WorkoutReminderService.DueLocalDate(july.AddHours(23).AddMinutes(29), r));            // 19:29 local
        Assert.Equal(new DateOnly(2030, 7, 1), WorkoutReminderService.DueLocalDate(july.AddHours(23).AddMinutes(31), r));
        Assert.Null(WorkoutReminderService.DueLocalDate(july.AddDays(1).AddHours(2).AddMinutes(31), r)); // 22:31 local: > 3 h late

        r.LastHandledDate = "2030-07-01";
        Assert.Null(WorkoutReminderService.DueLocalDate(july.AddHours(23).AddMinutes(40), r));

        Assert.Null(WorkoutReminderService.DueLocalDate(july, new WorkoutReminderEntity { Enabled = true, Time = "00:00", TimeZone = "Nope/Zone" }));
        Assert.Null(WorkoutReminderService.DueLocalDate(july, new WorkoutReminderEntity { Enabled = false, Time = "00:00", TimeZone = "UTC" }));
    }

    [Fact]
    public void Payload_is_translated()
    {
        using var en = JsonDocument.Parse(WorkoutReminderService.BuildPayload("en", ["Pecho", "Tríceps"], 5, 18));
        Assert.Equal("Today: Chest · Triceps", en.RootElement.GetProperty("title").GetString());
        using var fr = JsonDocument.Parse(WorkoutReminderService.BuildPayload("fr", [], 2, 6));
        Assert.Equal("Séance aujourd'hui", fr.RootElement.GetProperty("title").GetString());
    }
}
