using System.Globalization;
using System.Security.Claims;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Api.Endpoints;

/// <summary>
/// One-tap deload week: the user turns it on for the current (local) week and the workout
/// screen serves half the sets at ~90 % of the weight. It ends by itself next Monday.
/// Workouts done during it are saved with IsDeload so they don't feed the weight prefill,
/// the progression hints or the plateau warnings.
/// </summary>
public static class DeloadEndpoints
{
    /// <summary>Share of the planned sets kept (rounded up) and of the weight used.</summary>
    public const double SetsFactor = 0.5, WeightFactor = 0.9;

    public static WebApplication MapDeloadEndpoints(this WebApplication app)
    {
        static int Uid(ClaimsPrincipal user) => int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
        static string CurrentWeek(string? tz)
        {
            var zone = Push.WorkoutReminderService.FindZone(tz) ?? TimeZoneInfo.Utc;
            var monday = Summaries.WeeklySummary.MondayOf(Summaries.WeeklySummary.LocalDate(DateTime.UtcNow, zone));
            return monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        static object State(string week, bool active, int count) => new
        {
            active,
            weekStart = week,
            until = DateOnly.ParseExact(week, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            setsFactor = SetsFactor,
            weightFactor = WeightFactor,
            weeksDone = count,
        };

        app.MapGet("/deload", async (string? tz, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var week = CurrentWeek(tz);
            var weeks = await db.DeloadWeeks.Where(d => d.UserId == userId).Select(d => d.WeekStart).ToListAsync();
            return Results.Ok(State(week, weeks.Contains(week), weeks.Count));
        })
        .WithName("GetDeload")
        .RequireAuthorization();

        app.MapPut("/deload", async (SetDeloadRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var week = CurrentWeek(req.TimeZone);
            var row = await db.DeloadWeeks.FirstOrDefaultAsync(d => d.UserId == userId && d.WeekStart == week);
            if (req.Active && row is null)
                db.DeloadWeeks.Add(new DeloadWeekEntity { UserId = userId, WeekStart = week, CreatedAt = DateTime.UtcNow });
            else if (!req.Active && row is not null)
                db.DeloadWeeks.Remove(row);
            await db.SaveChangesAsync();
            var count = await db.DeloadWeeks.CountAsync(d => d.UserId == userId);
            return Results.Ok(State(week, req.Active, count));
        })
        .WithName("SetDeload")
        .RequireAuthorization();

        return app;
    }
}

public record SetDeloadRequest(bool Active, string? TimeZone);
