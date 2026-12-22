using System.Globalization;
using System.Text.Json;
using FitCycle.Api.Endpoints;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Api.Summaries;

/// <summary>
/// The week in review (Monday–Sunday in the user's time zone): workouts against the plan, sets,
/// volume, time, records, sets per muscle group and the change from the week before. Shown on
/// the #week page and pushed on Sunday evening.
/// </summary>
public static class WeeklySummary
{
    /// <summary>A session longer than this was left open by mistake: it counts this much.</summary>
    private static readonly TimeSpan MaxSessionLength = TimeSpan.FromHours(4);

    public record Totals(int Workouts, int Sets, double Volume, int Minutes);
    public record Record(string Name, double E1rm, double Previous, double Weight, int Reps);
    public record GroupSets(string Name, int Sets);
    public record Result(
        string WeekStart, string WeekEnd, bool IsCurrent,
        int Planned, Totals Week, Totals Previous,
        bool[] Days, List<Record> Records, List<GroupSets> Groups, int StreakWeeks);

    /// <summary>Monday of the week that holds <paramref name="date"/>.</summary>
    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public static DateOnly LocalDate(DateTime utc, TimeZoneInfo tz) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz));

    /// <summary>
    /// Builds the summary of the week starting <paramref name="monday"/>. <paramref name="sessions"/>
    /// must include every earlier session (records compare against all history).
    /// </summary>
    public static Result Build(IReadOnlyList<WorkoutSession> sessions, TimeZoneInfo tz, DateOnly monday, int plannedDays, DateOnly today)
    {
        var byWeek = sessions
            .Select(s => (Session: s, Date: LocalDate(s.CompletedAt, tz)))
            .ToList();
        var sunday = monday.AddDays(6);
        var week = byWeek.Where(x => x.Date >= monday && x.Date <= sunday).ToList();
        var isCurrent = today >= monday && today <= sunday;
        // While the week is under way, compare with last week up to the same weekday.
        var prevEnd = isCurrent ? today.AddDays(-7) : monday.AddDays(-1);
        var prev = byWeek.Where(x => x.Date >= monday.AddDays(-7) && x.Date <= prevEnd).ToList();

        var days = new bool[7];
        foreach (var x in week) days[x.Date.DayNumber - monday.DayNumber] = true;

        // Records: best estimated 1RM this week above everything before it (first-time lifts don't count).
        var before = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in byWeek.Where(x => x.Date < monday))
            foreach (var log in x.Session.ExerciseLogs)
                if (WorkoutEndpoints.BestSetOneRm(log.SetDetails, log.Reps, (double)log.Weight) is { } b)
                    before[log.ExerciseName] = Math.Max(before.GetValueOrDefault(log.ExerciseName), b.E1rm);

        var bestThisWeek = new Dictionary<string, (string Name, double E1rm, double W, int R)>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in week)
            foreach (var log in x.Session.ExerciseLogs)
                if (WorkoutEndpoints.BestSetOneRm(log.SetDetails, log.Reps, (double)log.Weight) is { } b
                    && (!bestThisWeek.TryGetValue(log.ExerciseName, out var cur) || b.E1rm > cur.E1rm))
                    bestThisWeek[log.ExerciseName] = (log.ExerciseName, b.E1rm, b.Weight, b.Reps);

        var records = bestThisWeek.Values
            .Where(b => before.TryGetValue(b.Name, out var p) && b.E1rm > p + 0.05)
            .Select(b => new Record(b.Name, b.E1rm, before[b.Name], b.W, b.R))
            .OrderByDescending(r => (r.E1rm - r.Previous) / r.Previous)
            .ToList();

        var groups = week.SelectMany(x => x.Session.ExerciseLogs)
            .Where(l => !string.IsNullOrWhiteSpace(l.MuscleGroupName) && SetCount(l) > 0)
            .GroupBy(l => l.MuscleGroupName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GroupSets(g.Key, g.Sum(SetCount)))
            .OrderByDescending(g => g.Sets)
            .ToList();

        // Weeks in a row with at least one workout, ending with this one (or the one before, while
        // this week is still under way and empty).
        var trainedWeeks = byWeek.Select(x => MondayOf(x.Date)).ToHashSet();
        var streak = 0;
        var w = monday;
        if (isCurrent && !trainedWeeks.Contains(w)) w = w.AddDays(-7);
        while (trainedWeeks.Contains(w)) { streak++; w = w.AddDays(-7); }

        return new Result(
            Iso(monday), Iso(sunday), isCurrent,
            plannedDays, Sum(week.Select(x => x.Session)), Sum(prev.Select(x => x.Session)),
            days, records, groups, streak);
    }

    /// <summary>Loads the user's history up to that Sunday and builds the summary.</summary>
    public static async Task<Result> LoadAsync(FitCycleDbContext db, int userId, TimeZoneInfo tz, DateOnly monday, DateOnly today, CancellationToken ct = default)
    {
        // A day of margin each side for time zones; Build filters by local date.
        var endUtc = monday.AddDays(8).ToDateTime(TimeOnly.MinValue);
        var sessions = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.CompletedAt < endUtc)
            .Include(s => s.ExerciseLogs)
            .ToListAsync(ct);
        var planned = await db.DayExercises.Where(e => e.UserId == userId).Select(e => e.Day).Distinct().CountAsync(ct);
        return Build(sessions, tz, monday, planned, today);
    }

    private static bool HasDetails(WorkoutExerciseLog log)
    {
        if (string.IsNullOrWhiteSpace(log.SetDetails)) return false;
        try
        {
            using var doc = JsonDocument.Parse(log.SetDetails);
            return doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Sets of a log: one per entry in its set details, else the summary count.</summary>
    public static int SetCount(WorkoutExerciseLog log)
    {
        if (!string.IsNullOrWhiteSpace(log.SetDetails))
        {
            try
            {
                using var doc = JsonDocument.Parse(log.SetDetails);
                if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
                    return doc.RootElement.GetArrayLength();
            }
            catch (JsonException) { /* fall back */ }
        }
        return Math.Max(0, log.Sets);
    }

    private static Totals Sum(IEnumerable<WorkoutSession> sessions)
    {
        int workouts = 0, sets = 0;
        double volume = 0, minutes = 0;
        foreach (var s in sessions)
        {
            workouts++;
            var length = s.CompletedAt - s.StartedAt;
            if (length > TimeSpan.Zero) minutes += Math.Min(length.TotalMinutes, MaxSessionLength.TotalMinutes);
            foreach (var log in s.ExerciseLogs)
            {
                sets += SetCount(log);
                var weighted = WorkoutEndpoints.WeightedSets(log.SetDetails, log.Reps, (double)log.Weight);
                // Without per-set details WeightedSets returns the summary once: it stands for every set.
                var perSet = HasDetails(log) ? 1 : Math.Max(1, log.Sets);
                volume += weighted.Sum(x => x.Weight * x.Reps) * perSet;
            }
        }
        return new Totals(workouts, sets, Math.Round(volume), (int)Math.Round(minutes));
    }

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ── Sunday push ────────────────────────────────────────────────────────

    public static string BuildPushPayload(string? lang, Result r)
    {
        lang = lang is "en" or "fr" ? lang : "es";
        var n = r.Week.Workouts;
        var vol = FormatThousands(r.Week.Volume, lang);
        var recs = r.Records.Count;
        string title, body;
        if (n == 0)
        {
            (title, body) = lang switch
            {
                "en" => ("Your week", "No workouts this week. A new one starts tomorrow: let's go!"),
                "fr" => ("Votre semaine", "Pas de séance cette semaine. Une nouvelle commence demain : on y va !"),
                _ => ("Tu semana", "Esta semana no has entrenado. Mañana empieza otra: ¡a por ella!"),
            };
        }
        else
        {
            var planned = r.Planned > 0 ? r.Planned : (int?)null;
            title = lang switch
            {
                "en" => planned is int p ? $"Your week: {n} of {p} workouts" : $"Your week: {n} workout{(n == 1 ? "" : "s")}",
                "fr" => planned is int p2 ? $"Votre semaine : {n} séance{(n == 1 ? "" : "s")} sur {p2}" : $"Votre semaine : {n} séance{(n == 1 ? "" : "s")}",
                _ => planned is int p3 ? $"Tu semana: {n} de {p3} entrenos" : $"Tu semana: {n} entreno{(n == 1 ? "" : "s")}",
            };
            var parts = new List<string>
            {
                lang switch { "en" => $"{r.Week.Sets} sets", "fr" => $"{r.Week.Sets} séries", _ => $"{r.Week.Sets} series" },
            };
            if (r.Week.Volume > 0) parts.Add($"{vol} kg");
            if (recs > 0) parts.Add(lang switch
            {
                "en" => recs == 1 ? "1 record" : $"{recs} records",
                "fr" => recs == 1 ? "1 record" : $"{recs} records",
                _ => recs == 1 ? "1 récord" : $"{recs} récords",
            });
            var tail = lang switch { "en" => "Tap to see your summary.", "fr" => "Touchez pour voir le bilan.", _ => "Toca para ver el resumen." };
            body = string.Join(" · ", parts) + ". " + tail;
        }
        return JsonSerializer.Serialize(new { title, body, tag = "fc-week", url = "/#week/" + r.WeekStart });
    }

    private static string FormatThousands(double v, string lang)
    {
        // Fixed separators: no dependency on the cultures installed in the container.
        var nf = new NumberFormatInfo { NumberGroupSeparator = lang switch { "en" => ",", "fr" => "\u202F", _ => "." } };
        return Math.Round(v).ToString("#,0", nf);
    }
}
