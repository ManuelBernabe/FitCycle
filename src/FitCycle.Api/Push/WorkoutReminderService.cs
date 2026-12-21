using System.Globalization;
using System.Text.Json;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Api.Push;

/// <summary>
/// Daily "today's workout" reminder. Once a minute it looks for users whose reminder time has
/// come in their own time zone and, if today's routine day has exercises and nothing was
/// logged yet today, pushes "Hoy toca Pecho · Tríceps" to all their devices. Each user is
/// handled at most once per local day (<see cref="WorkoutReminderEntity.LastHandledDate"/>),
/// so restarts and multiple ticks never double-send.
/// </summary>
public sealed class WorkoutReminderService(IServiceScopeFactory scopes, RestPushScheduler pusher, ILogger<WorkoutReminderService> logger) : BackgroundService
{
    /// <summary>Past this, a missed reminder (server down at that time) is dropped instead of sent late.</summary>
    public static readonly TimeSpan LateWindow = TimeSpan.FromHours(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try { await RunOnceAsync(DateTime.UtcNow, stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "[REMINDER] tick failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// The local date the reminder is due for at <paramref name="utcNow"/>, or null when it isn't
    /// due (before the time, past the late window, already handled today, or bad settings).
    /// </summary>
    public static DateOnly? DueLocalDate(DateTime utcNow, WorkoutReminderEntity r)
    {
        if (!r.Enabled || !TryParseTime(r.Time, out var at)) return null;
        var tz = FindZone(r.TimeZone);
        if (tz is null) return null;
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
        var today = DateOnly.FromDateTime(local);
        if (r.LastHandledDate == today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) return null;
        var since = local.TimeOfDay - at.ToTimeSpan();
        return since >= TimeSpan.Zero && since < LateWindow ? today : null;
    }

    public static bool TryParseTime(string? s, out TimeOnly t) =>
        TimeOnly.TryParseExact(s ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

    public static TimeZoneInfo? FindZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception) { return null; }
    }

    /// <summary>Handles every reminder due at <paramref name="utcNow"/>. Returns how many pushes went out.</summary>
    public async Task<int> RunOnceAsync(DateTime utcNow, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FitCycleDbContext>();
        var reminders = await db.WorkoutReminders.Where(r => r.Enabled).ToListAsync(ct);
        var sent = 0;
        foreach (var r in reminders)
        {
            if (DueLocalDate(utcNow, r) is not { } today) continue;
            r.LastHandledDate = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            await db.SaveChangesAsync(ct); // mark first: a crash mid-send must not repeat it every minute

            var day = today.DayOfWeek;
            var exerciseCount = await db.DayExercises.CountAsync(e => e.UserId == r.UserId && e.Day == day, ct);
            if (exerciseCount == 0) continue; // rest day

            // Already trained today (local day → UTC range)?
            var tz = FindZone(r.TimeZone)!;
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(today.ToDateTime(TimeOnly.MinValue), tz);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(today.AddDays(1).ToDateTime(TimeOnly.MinValue), tz);
            var done = await db.WorkoutSessions.AnyAsync(w => w.UserId == r.UserId && w.CompletedAt >= startUtc && w.CompletedAt < endUtc, ct);
            if (done) { logger.LogInformation("[REMINDER] user {User}: already trained today, skipped", r.UserId); continue; }

            var subs = await db.PushSubscriptions.Where(s => s.UserId == r.UserId).Select(s => s.Id).ToListAsync(ct);
            if (subs.Count == 0) { logger.LogInformation("[REMINDER] user {User}: no device with push", r.UserId); continue; }

            var groups = await db.DayMuscleGroups.Where(g => g.UserId == r.UserId && g.Day == day)
                .Select(g => g.MuscleGroup!.Name).ToListAsync(ct);
            var sets = await db.DayExercises.Where(e => e.UserId == r.UserId && e.Day == day).SumAsync(e => e.Sets, ct);
            var payload = BuildPayload(r.Lang, groups, exerciseCount, sets);
            foreach (var id in subs)
            {
                var result = await pusher.SendAsync(id, payload, ct, ttlSeconds: (int)LateWindow.TotalSeconds);
                if (result == PushResult.Sent) sent++;
            }
            logger.LogInformation("[REMINDER] user {User}: sent to {Count} device(s)", r.UserId, subs.Count);
        }
        return sent;
    }

    private static readonly Dictionary<string, (string En, string Fr)> GroupNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Pecho"] = ("Chest", "Poitrine"), ["Espalda"] = ("Back", "Dos"), ["Hombros"] = ("Shoulders", "Épaules"),
        ["Bíceps"] = ("Biceps", "Biceps"), ["Tríceps"] = ("Triceps", "Triceps"), ["Piernas"] = ("Legs", "Jambes"),
        ["Abdominales"] = ("Abs", "Abdominaux"), ["Glúteos"] = ("Glutes", "Fessiers"),
    };

    public static string BuildPayload(string? lang, IEnumerable<string> groups, int exercises, int sets)
    {
        lang = lang is "en" or "fr" ? lang : "es";
        var names = groups.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct()
            .Select(g => lang == "es" || !GroupNames.TryGetValue(g, out var tr) ? g : lang == "en" ? tr.En : tr.Fr)
            .ToList();
        var what = names.Count > 0 ? string.Join(" · ", names) : null;
        var (title, body) = lang switch
        {
            "en" => (what is null ? "Workout day today" : $"Today: {what}", $"{exercises} exercises · {sets} sets. Let's go!"),
            "fr" => (what is null ? "Séance aujourd'hui" : $"Aujourd'hui : {what}", $"{exercises} exercices · {sets} séries. On y va !"),
            _ => (what is null ? "Hoy toca entrenar" : $"Hoy toca {what}", $"{exercises} ejercicios · {sets} series. ¡A por ello!"),
        };
        return JsonSerializer.Serialize(new { title, body, tag = "fc-reminder", url = "/#home" });
    }
}
