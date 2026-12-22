using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using FitCycle.Infrastructure.Repositories;
using FitCycle.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FitCycle.Api.Endpoints;

/// <summary>Workout history, stats, calendar, achievements, CSV export, last weights and exercise notes.</summary>
public static class WorkoutEndpoints
{
    public static WebApplication MapWorkoutEndpoints(this WebApplication app)
    {
        // -- Historial de entrenamientos --
        app.MapPost("/workouts", (SaveWorkoutRequest request, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            // 1. Compute PRs BEFORE saving the new session so we compare against the previous best
            var prs = new List<object>();
            // NOTE: the GroupBy/Max must run in memory (AsEnumerable). The EF SQLite provider
            // cannot translate aggregates over decimal columns — with Max(l => l.Weight) inside
            // the query this endpoint threw 500 on EVERY save, and the client treated it as an
            // offline save: the workout looked saved but never persisted (weights "reset to 0").
            var historicalMaxByExerciseId = db.WorkoutSessions
                .Where(s => s.UserId == userId)
                .SelectMany(s => s.ExerciseLogs)
                .Where(l => l.Weight > 0)
                .Select(l => new { l.ExerciseId, l.Weight })
                .AsEnumerable()
                .GroupBy(l => l.ExerciseId)
                .ToDictionary(g => g.Key, g => g.Max(l => l.Weight));

            foreach (var ex in request.Exercises)
            {
                if (ex.Weight <= 0) continue;
                var prevMax = historicalMaxByExerciseId.TryGetValue(ex.ExerciseId, out var p) ? p : 0m;
                if (ex.Weight > prevMax)
                {
                    prs.Add(new
                    {
                        exerciseId = ex.ExerciseId,
                        exerciseName = ex.ExerciseName,
                        type = "weight",
                        previousMax = prevMax,
                        newMax = ex.Weight
                    });
                }
            }

            var session = new WorkoutSession
            {
                UserId = userId,
                Day = request.Day,
                StartedAt = request.StartedAt,
                CompletedAt = request.CompletedAt,
                IsDeload = request.Deload,
                ExerciseLogs = request.Exercises.Select(e => new WorkoutExerciseLog
                {
                    ExerciseId = e.ExerciseId,
                    ExerciseName = e.ExerciseName,
                    Sets = e.Sets,
                    Reps = e.Reps,
                    Weight = e.Weight,
                    MuscleGroupName = e.MuscleGroupName,
                    SetDetails = e.SetDetails ?? string.Empty
                }).ToList()
            };

            db.WorkoutSessions.Add(session);
            db.SaveChanges();
            return Results.Created($"/workouts/{session.Id}", new { session, prs });
        })
        .WithName("SaveWorkout")
        .RequireAuthorization();

        app.MapGet("/workouts", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .Take(50)
                .ToList();
            return Results.Ok(sessions);
        })
        .WithName("GetWorkouts")
        .RequireAuthorization();

        app.MapGet("/workouts/stats", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .ToList();

            var totalWorkouts = sessions.Count;
            var totalSets = sessions.SelectMany(s => s.ExerciseLogs).Sum(l => l.Sets);
            var totalReps = sessions.SelectMany(s => s.ExerciseLogs).Sum(l => l.Sets * l.Reps);

            // Workouts per week (last 4 weeks)
            var now = DateTime.UtcNow;
            var weeksAgo4 = now.AddDays(-28);
            var recentSessions = sessions.Where(s => s.CompletedAt >= weeksAgo4).ToList();
            var weeklyData = Enumerable.Range(0, 4).Select(weekOffset =>
            {
                var weekStart = now.AddDays(-(weekOffset + 1) * 7);
                var weekEnd = now.AddDays(-weekOffset * 7);
                return new
                {
                    week = $"week_{weekOffset}",
                    count = recentSessions.Count(s => s.CompletedAt >= weekStart && s.CompletedAt < weekEnd)
                };
            }).Reverse().ToList();

            // Most frequent exercises
            var topExercises = sessions
                .SelectMany(s => s.ExerciseLogs)
                .GroupBy(l => l.ExerciseName)
                .Select(g => new { name = g.Key, count = g.Count() })
                .OrderByDescending(x => x.count)
                .Take(5)
                .ToList();

            // Weight progression for top 10 exercises by frequency
            var allLogs = sessions.SelectMany(s => s.ExerciseLogs).ToList();
            var top10Exercises = allLogs
                .GroupBy(l => l.ExerciseName)
                .OrderByDescending(g => g.Count())
                .Take(10)
                .Select(g => g.Key)
                .ToList();

            var weightProgress = top10Exercises.Select(exerciseName =>
            {
                var entries = sessions
                    .Where(s => s.ExerciseLogs.Any(l => l.ExerciseName == exerciseName && l.Weight > 0))
                    .OrderBy(s => s.CompletedAt)
                    .Select(s => new
                    {
                        date = s.CompletedAt,
                        weight = s.ExerciseLogs
                            .Where(l => l.ExerciseName == exerciseName && l.Weight > 0)
                            .Max(l => l.Weight)
                    })
                    .ToList();

                return new { exerciseName, entries };
            })
            .Where(x => x.entries.Count > 0)
            .ToList();

            return Results.Ok(new
            {
                totalWorkouts,
                totalSets,
                totalReps,
                weeklyData,
                topExercises,
                weightProgress
            });
        })
        .WithName("GetWorkoutStats")
        .RequireAuthorization();

        // -- Calendar: workouts per day in a date range --
        app.MapGet("/workouts/calendar", (DateTime? from, DateTime? to, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var rangeFrom = from ?? DateTime.UtcNow.AddMonths(-3);
            var rangeTo = to ?? DateTime.UtcNow.AddDays(1);

            // Load then project in memory: a per-session Distinct() subquery needs SQL APPLY,
            // which SQLite can't translate (this endpoint used to fail with a 500).
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId && w.CompletedAt >= rangeFrom && w.CompletedAt <= rangeTo)
                .OrderBy(s => s.CompletedAt)
                .Select(s => new
                {
                    s.Id,
                    s.CompletedAt,
                    s.Day,
                    Groups = s.ExerciseLogs.Select(l => l.MuscleGroupName).ToList(),
                })
                .AsEnumerable()
                .Select(s => new
                {
                    id = s.Id,
                    date = s.CompletedAt,
                    day = (int)s.Day,
                    exerciseCount = s.Groups.Count,
                    muscleGroups = s.Groups.Where(m => !string.IsNullOrEmpty(m)).Distinct().ToList(),
                })
                .ToList();

            return Results.Ok(new { from = rangeFrom, to = rangeTo, sessions });
        })
        .WithName("GetWorkoutCalendar")
        .RequireAuthorization();

        // -- Achievements: computed on-the-fly (no DB table) --
        app.MapGet("/achievements", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId)
                .Include(s => s.ExerciseLogs)
                .OrderBy(s => s.CompletedAt)
                .ToList();

            var totalWorkouts = sessions.Count;
            var totalVolume = sessions
                .SelectMany(s => s.ExerciseLogs)
                .Sum(l => (decimal)(l.Sets * l.Reps) * l.Weight);
            var maxWeightAnyExercise = sessions.SelectMany(s => s.ExerciseLogs).Where(l => l.Weight > 0).Select(l => (decimal?)l.Weight).Max() ?? 0;
            var firstDate = sessions.FirstOrDefault()?.CompletedAt;
            var lastDate = sessions.LastOrDefault()?.CompletedAt;
            var weeksActive = firstDate.HasValue && lastDate.HasValue
                ? (int)Math.Ceiling((lastDate.Value - firstDate.Value).TotalDays / 7)
                : 0;

            // Define achievements as (code, threshold, label, icon)
            var defs = new[]
            {
                new { code = "first_workout", threshold = (decimal)1, current = (decimal)totalWorkouts, icon = "🥇", labelEs = "Primer entreno", labelEn = "First workout" },
                new { code = "10_workouts", threshold = (decimal)10, current = (decimal)totalWorkouts, icon = "🎯", labelEs = "10 entrenos", labelEn = "10 workouts" },
                new { code = "25_workouts", threshold = (decimal)25, current = (decimal)totalWorkouts, icon = "🏃", labelEs = "25 entrenos", labelEn = "25 workouts" },
                new { code = "50_workouts", threshold = (decimal)50, current = (decimal)totalWorkouts, icon = "💪", labelEs = "50 entrenos", labelEn = "50 workouts" },
                new { code = "100_workouts", threshold = (decimal)100, current = (decimal)totalWorkouts, icon = "🏆", labelEs = "100 entrenos", labelEn = "100 workouts" },
                new { code = "volume_10k", threshold = 10000m, current = totalVolume, icon = "🏋️", labelEs = "10.000 kg volumen total", labelEn = "10,000 kg total volume" },
                new { code = "volume_50k", threshold = 50000m, current = totalVolume, icon = "🦾", labelEs = "50.000 kg volumen total", labelEn = "50,000 kg total volume" },
                new { code = "volume_100k", threshold = 100000m, current = totalVolume, icon = "⚡", labelEs = "100.000 kg volumen total", labelEn = "100,000 kg total volume" },
                new { code = "weight_100kg", threshold = 100m, current = maxWeightAnyExercise, icon = "💯", labelEs = "100 kg en cualquier ejercicio", labelEn = "100 kg on any exercise" },
                new { code = "weight_150kg", threshold = 150m, current = maxWeightAnyExercise, icon = "🔥", labelEs = "150 kg en cualquier ejercicio", labelEn = "150 kg on any exercise" },
                new { code = "weeks_4", threshold = 4m, current = (decimal)weeksActive, icon = "📅", labelEs = "1 mes entrenando", labelEn = "1 month training" },
                new { code = "weeks_12", threshold = 12m, current = (decimal)weeksActive, icon = "📆", labelEs = "3 meses entrenando", labelEn = "3 months training" },
                new { code = "weeks_26", threshold = 26m, current = (decimal)weeksActive, icon = "🗓️", labelEs = "6 meses entrenando", labelEn = "6 months training" },
            };

            var result = defs.Select(d => new
            {
                code = d.code,
                unlocked = d.current >= d.threshold,
                icon = d.icon,
                labelEs = d.labelEs,
                labelEn = d.labelEn,
                progress = d.threshold > 0 ? Math.Min(100, Math.Round((double)(d.current / d.threshold) * 100)) : 0,
                current = d.current,
                threshold = d.threshold
            }).ToList();

            return Results.Ok(new
            {
                totalWorkouts,
                totalVolume,
                maxWeight = maxWeightAnyExercise,
                weeksActive,
                achievements = result
            });
        })
        .WithName("GetAchievements")
        .RequireAuthorization();

        // -- Export workouts to CSV --
        app.MapGet("/export/workouts.csv", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .ToList();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Date,Day,Duration_min,Exercise,Sets,Reps,Weight_kg,MuscleGroup,SetDetails");
            static string Esc(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

            foreach (var s in sessions)
            {
                var date = s.CompletedAt.ToString("yyyy-MM-dd HH:mm");
                var day = s.Day.ToString();
                var durMin = (int)Math.Round((s.CompletedAt - s.StartedAt).TotalMinutes);
                foreach (var l in s.ExerciseLogs)
                {
                    sb.Append(Esc(date)).Append(',')
                      .Append(Esc(day)).Append(',')
                      .Append(durMin).Append(',')
                      .Append(Esc(l.ExerciseName)).Append(',')
                      .Append(l.Sets).Append(',')
                      .Append(l.Reps).Append(',')
                      .Append(l.Weight).Append(',')
                      .Append(Esc(l.MuscleGroupName)).Append(',')
                      .Append(Esc(l.SetDetails))
                      .AppendLine();
                }
            }

            return Results.File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"fitcycle-workouts-{DateTime.UtcNow:yyyyMMdd}.csv");
        })
        .WithName("ExportWorkoutsCsv")
        .RequireAuthorization();

        app.MapGet("/workouts/exercise/{exerciseId}/progress", (int exerciseId, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var logs = db.WorkoutExerciseLogs
                .Include(l => l.WorkoutSession)
                .Where(l => l.ExerciseId == exerciseId && l.Weight > 0 && l.WorkoutSession!.UserId == userId)
                .OrderBy(l => l.WorkoutSession!.CompletedAt)
                .Select(l => new { date = l.WorkoutSession!.CompletedAt, weight = l.Weight, sets = l.Sets, reps = l.Reps })
                .ToList();
            return Results.Ok(logs);
        })
        .WithName("GetExerciseProgress")
        .RequireAuthorization();

        // Estimated 1RM (Epley) per session for every weighted exercise the user has logged.
        // Grouped by name (case-insensitive) so history survives re-imports that changed the
        // ExerciseId. Each point is the session's best set; sets above 15 reps are ignored
        // because Epley is unreliable there. Most-trained exercises first.
        app.MapGet("/workouts/one-rm", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var logs = db.WorkoutExerciseLogs
                .Where(l => l.WorkoutSession!.UserId == userId)
                .Select(l => new
                {
                    l.ExerciseId, l.ExerciseName, l.MuscleGroupName, l.Reps, l.Weight, l.SetDetails,
                    Date = l.WorkoutSession!.CompletedAt,
                })
                .ToList();

            var result = logs
                .Where(l => !string.IsNullOrWhiteSpace(l.ExerciseName))
                .GroupBy(l => l.ExerciseName.Trim().ToLowerInvariant())
                .Select(g =>
                {
                    var points = g
                        .Select(l => new { l.Date, Best = BestSetOneRm(l.SetDetails, l.Reps, (double)l.Weight) })
                        .Where(p => p.Best is not null)
                        .OrderBy(p => p.Date)
                        .Select(p => new { date = p.Date, e1rm = p.Best!.Value.E1rm, weight = p.Best.Value.Weight, reps = p.Best.Value.Reps })
                        .ToList();
                    var records = RepRecords(g.SelectMany(l => WeightedSets(l.SetDetails, l.Reps, (double)l.Weight).Select(x => (x.Weight, x.Reps, l.Date))))
                        .Select(r => new { reps = r.Target, weight = r.Weight, actualReps = r.Reps, date = r.Date })
                        .ToList();
                    var latest = g.OrderByDescending(l => l.Date).First();
                    return new
                    {
                        exerciseId = latest.ExerciseId,
                        name = latest.ExerciseName.Trim(),
                        muscleGroup = latest.MuscleGroupName,
                        points,
                        records,
                    };
                })
                .Where(e => e.points.Count > 0)
                .OrderByDescending(e => e.points.Count)
                .ThenBy(e => e.name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return Results.Ok(result);
        })
        .WithName("GetOneRmProgress")
        .RequireAuthorization();

        // Exercises whose estimated 1RM has stopped going up ("stalled") or is clearly going
        // down ("dropping"), from the same per-session points as the 1RM chart. Only lifts
        // trained in the last 3 weeks are considered; see DetectPlateau for the rules.
        app.MapGet("/workouts/plateaus", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var now = DateTime.UtcNow;
            var since = now.AddDays(-PlateauWindowDays);
            var logs = db.WorkoutExerciseLogs
                .Where(l => l.WorkoutSession!.UserId == userId && l.WorkoutSession!.CompletedAt >= since && !l.WorkoutSession.IsDeload)
                .Select(l => new { l.ExerciseId, l.ExerciseName, l.MuscleGroupName, l.Reps, l.Weight, l.SetDetails, Date = l.WorkoutSession!.CompletedAt })
                .ToList();
            var found = logs
                .Where(l => !string.IsNullOrWhiteSpace(l.ExerciseName))
                .GroupBy(l => l.ExerciseName.Trim().ToLowerInvariant())
                .Select(g =>
                {
                    var points = g
                        .Select(l => (l.Date, Best: BestSetOneRm(l.SetDetails, l.Reps, (double)l.Weight)))
                        .Where(p => p.Best is not null)
                        .Select(p => (p.Date, p.Best!.Value.E1rm))
                        .ToList();
                    var latest = g.OrderByDescending(l => l.Date).First();
                    return (latest, plateau: DetectPlateau(points, now));
                })
                .Where(x => x.plateau is not null)
                .Select(x => new
                {
                    exerciseId = x.latest.ExerciseId,
                    name = x.latest.ExerciseName.Trim(),
                    muscleGroup = x.latest.MuscleGroupName,
                    status = x.plateau!.Status,
                    sessionsSinceBest = x.plateau.SessionsSinceBest,
                    daysSinceBest = x.plateau.DaysSinceBest,
                    best = x.plateau.Best,
                    bestDate = x.plateau.BestDate,
                    recent = x.plateau.RecentAvg,
                    dropPct = x.plateau.DropPct,
                })
                .OrderBy(x => x.status == "dropping" ? 0 : 1)
                .ThenByDescending(x => x.sessionsSinceBest)
                .ToList();
            var dropping = found.Count(x => x.status == "dropping");
            return Results.Ok(new
            {
                exercises = found,
                // Several lifts going down at once points to accumulated fatigue, not to one
                // exercise needing a change: suggest a deload week instead.
                deloadSuggested = dropping >= 2 || found.Count >= 4,
            });
        })
        .WithName("GetPlateaus")
        .RequireAuthorization();

        // Last N sessions of ONE exercise, set by set — powers the in-workout history modal.
        // Matches by ExerciseId OR by name (case-insensitive) so history survives re-imports
        // that moved the movement to a new Exercise row (same rationale as last-weights).
        app.MapGet("/workouts/exercise/{exerciseId}/history", (int exerciseId, string? name, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var nameLower = (name ?? string.Empty).Trim().ToLower();
            var logs = db.WorkoutExerciseLogs
                .Include(l => l.WorkoutSession)
                .Where(l => l.WorkoutSession!.UserId == userId
                    && (l.ExerciseId == exerciseId || (nameLower != "" && l.ExerciseName.ToLower() == nameLower)))
                .OrderByDescending(l => l.WorkoutSession!.CompletedAt)
                .Take(6)
                .Select(l => new
                {
                    date = l.WorkoutSession!.CompletedAt,
                    weight = l.Weight,
                    sets = l.Sets,
                    reps = l.Reps,
                    setDetails = l.SetDetails
                })
                .ToList();
            return Results.Ok(logs);
        })
        .WithName("GetExerciseHistory")
        .RequireAuthorization();

        // Exercises trained lately, newest first, with their last sets: the exercise picker
        // (swap / add / free workout) suggests them first and prefills from them.
        app.MapGet("/workouts/recent-exercises", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var since = DateTime.UtcNow.AddDays(-180);
            var logs = db.WorkoutExerciseLogs.AsNoTracking()
                .Where(l => l.WorkoutSession!.UserId == userId && l.WorkoutSession.CompletedAt >= since && !l.WorkoutSession.IsDeload)
                .Select(l => new { l.ExerciseId, l.ExerciseName, l.MuscleGroupName, l.SetDetails, l.Sets, l.Reps, l.Weight, Date = l.WorkoutSession!.CompletedAt })
                .ToList();
            var recent = logs
                .Where(l => !string.IsNullOrWhiteSpace(l.ExerciseName))
                .GroupBy(l => l.ExerciseName.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var last = g.OrderByDescending(l => l.Date).First();
                    return new
                    {
                        exerciseId = last.ExerciseId,
                        name = last.ExerciseName,
                        muscleGroupName = last.MuscleGroupName,
                        lastDate = DateTime.SpecifyKind(last.Date, DateTimeKind.Utc),
                        count = g.Count(),
                        sets = last.Sets,
                        reps = last.Reps,
                        weight = last.Weight,
                        setDetails = last.SetDetails,
                    };
                })
                .OrderByDescending(x => x.lastDate)
                .Take(60)
                .ToList();
            return Results.Ok(recent);
        })
        .WithName("GetRecentExercises")
        .RequireAuthorization();

        // Get last weights used per exercise for a given day (from most recent completed workout)
        // Diagnostic: list every workout this user has saved for a given day so we can verify the pre-fill source.
        app.MapGet("/workouts/diag/{day}", (int day, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId && w.Day == (DayOfWeek)day)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .Take(20)
                .ToList();

            return Results.Ok(new
            {
                userId,
                day,
                dayName = ((DayOfWeek)day).ToString(),
                totalSessions = sessions.Count,
                sessions = sessions.Select(s => new
                {
                    id = s.Id,
                    startedAt = s.StartedAt,
                    completedAt = s.CompletedAt,
                    exerciseCount = s.ExerciseLogs.Count,
                    exercises = s.ExerciseLogs.Select(l => new
                    {
                        exerciseId = l.ExerciseId,
                        name = l.ExerciseName,
                        sets = l.Sets,
                        reps = l.Reps,
                        weight = l.Weight,
                        setDetails = l.SetDetails
                    })
                })
            });
        })
        .WithName("DiagWorkouts")
        .RequireAuthorization();

        app.MapGet("/workouts/last-weights/{day}", (int day, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            // Find the most recent completed workout for this day
            var lastSession = db.WorkoutSessions
                .Where(w => w.UserId == userId && w.Day == (DayOfWeek)day && !w.IsDeload)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .FirstOrDefault();

            // Fallback for exercises the same-weekday session doesn't have (trained on another
            // day, day changed, or history imported from Strong/Hevy): the latest log of each
            // exercise from ANY day, by name, so weight prefill and the progression hint work.
            var sameDayNames = lastSession?.ExerciseLogs.Select(l => l.ExerciseName.Trim().ToLower()).ToHashSet() ?? [];
            var latestByExercise = db.WorkoutExerciseLogs
                .Where(l => l.WorkoutSession!.UserId == userId && !l.WorkoutSession.IsDeload)
                .Select(l => new { l.ExerciseId, l.ExerciseName, l.Weight, l.Reps, l.Sets, l.SetDetails, l.WorkoutSession!.CompletedAt })
                .AsEnumerable()
                .Where(l => !string.IsNullOrWhiteSpace(l.ExerciseName) && !sameDayNames.Contains(l.ExerciseName.Trim().ToLower()))
                .GroupBy(l => l.ExerciseName.Trim().ToLower())
                .Select(g => g.OrderByDescending(l => l.CompletedAt).First())
                .Select(l => new
                {
                    exerciseId = l.ExerciseId, name = l.ExerciseName, weight = l.Weight, reps = l.Reps,
                    sets = l.Sets, setDetails = l.SetDetails, date = l.CompletedAt,
                })
                .ToList();

            if (lastSession is null)
                return Results.Ok(new { exercises = Array.Empty<object>(), latestByExercise });

            var exerciseWeights = lastSession.ExerciseLogs.Select(log => new
            {
                exerciseId = log.ExerciseId,
                // Name lets the client prefill by NAME when the routine was re-imported and the
                // exercise now lives under a different Exercise.Id (same movement, new row).
                name = log.ExerciseName,
                weight = log.Weight,
                reps = log.Reps,
                sets = log.Sets,
                setDetails = log.SetDetails
            }).ToList();

            return Results.Ok(new { date = lastSession.CompletedAt, exercises = exerciseWeights, latestByExercise });
        })
        .WithName("GetLastWeights")
        .RequireAuthorization();

        // -- Notas personales por ejercicio --
        // Keyed by exercise NAME (not id) so notes survive PDF re-imports, same as last-weights.
        app.MapGet("/exercise-notes", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var notes = db.UserExerciseNotes
                .Where(n => n.UserId == userId)
                .Select(n => new { exerciseName = n.ExerciseName, note = n.Note, updatedAt = n.UpdatedAt })
                .ToList();
            return Results.Ok(notes);
        })
        .WithName("GetExerciseNotes")
        .RequireAuthorization();

        app.MapPut("/exercise-notes", (SaveExerciseNoteRequest request, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var name = (request.ExerciseName ?? string.Empty).Trim();
            if (name.Length == 0) return Results.BadRequest(new { error = "exerciseName is required" });
            if (name.Length > 200) name = name[..200];
            var note = (request.Note ?? string.Empty).Trim();
            if (note.Length > 1000) note = note[..1000];

            var existing = db.UserExerciseNotes
                .FirstOrDefault(n => n.UserId == userId && n.ExerciseName.ToLower() == name.ToLower());

            if (note.Length == 0)
            {
                // Empty note = delete: the client clears a note by saving it empty.
                if (existing is not null) { db.UserExerciseNotes.Remove(existing); db.SaveChanges(); }
                return Results.Ok(new { exerciseName = name, note = string.Empty });
            }

            if (existing is null)
            {
                existing = new UserExerciseNoteEntity { UserId = userId, ExerciseName = name };
                db.UserExerciseNotes.Add(existing);
            }
            existing.Note = note;
            existing.UpdatedAt = DateTime.UtcNow;
            db.SaveChanges();
            return Results.Ok(new { exerciseName = existing.ExerciseName, note = existing.Note, updatedAt = existing.UpdatedAt });
        })
        .WithName("SaveExerciseNote")
        .RequireAuthorization();

        MapRestPush(app);
        MapImport(app);
        MapGoals(app);
        return app;
    }

    // -- Aviso de estancamiento --
    public const int PlateauWindowDays = 120;

    public record PlateauResult(string Status, int SessionsSinceBest, int DaysSinceBest, double Best, DateTime BestDate, double RecentAvg, int DropPct);

    /// <summary>
    /// Looks at the per-session estimated 1RM of one exercise over the last 120 days:
    /// - not trained in the last 21 days, or fewer than 5 sessions → nothing to say;
    /// - "dropping": the last 3 sessions all came after the best and average ≥ 7 % below it;
    /// - "stalled": 4+ sessions and 3+ weeks without beating the best (by more than 0.25 kg).
    /// </summary>
    public static PlateauResult? DetectPlateau(IEnumerable<(DateTime Date, double E1rm)> sessions, DateTime nowUtc)
    {
        var w = sessions.Where(p => p.Date >= nowUtc.AddDays(-PlateauWindowDays) && p.E1rm > 0).OrderBy(p => p.Date).ToList();
        if (w.Count < 5 || (nowUtc - w[^1].Date).TotalDays > 21) return null;
        var bestIdx = 0;
        for (var i = 1; i < w.Count; i++)
            if (w[i].E1rm > w[bestIdx].E1rm + 0.25) bestIdx = i;
        var best = w[bestIdx];
        var sinceBest = w.Count - 1 - bestIdx;
        var days = (int)Math.Floor((w[^1].Date - best.Date).TotalDays);
        var recent = Math.Round(w.TakeLast(3).Average(p => p.E1rm), 1);
        var drop = (int)Math.Round((1 - recent / best.E1rm) * 100);
        if (sinceBest >= 3 && drop >= 7)
            return new PlateauResult("dropping", sinceBest, days, best.E1rm, best.Date, recent, drop);
        if (sinceBest >= 4 && days >= 21)
            return new PlateauResult("stalled", sinceBest, days, best.E1rm, best.Date, recent, Math.Max(0, drop));
        return null;
    }

    // -- Importar historial desde Strong / Hevy (CSV) --
    private const int MaxImportChars = 15_000_000;
    private const int MaxImportSessions = 10_000;

    private static DateTime LocalToUtc(DateTime local, TimeZoneInfo? tz)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (tz is null) return DateTime.SpecifyKind(local, DateTimeKind.Utc);
        if (tz.IsInvalidTime(local)) local = local.AddHours(1); // skipped by a DST change
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    private static void MapImport(WebApplication app)
    {
        // dryRun=true only reports what would be imported (preview); the same call without it
        // saves. Sessions already in the account (same start time ±2 min) are skipped, so
        // importing the same file twice adds nothing.
        app.MapPost("/workouts/import", (ImportWorkoutsRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            if (string.IsNullOrWhiteSpace(req.Csv)) return Results.BadRequest(new { error = "empty" });
            if (req.Csv.Length > MaxImportChars) return Results.BadRequest(new { error = "too_large" });

            Import.ImportParseResult parsed;
            try { parsed = Import.WorkoutCsvImport.Parse(req.Csv, req.Unit == "lb" ? "lb" : "kg"); }
            catch (FormatException ex) { return Results.BadRequest(new { error = ex.Message == "unknown" ? "unknown_format" : "empty" }); }

            var sessions = parsed.Sessions.Where(s => s.Exercises.Any(e => e.Sets.Count > 0)).ToList();
            if (sessions.Count > MaxImportSessions) return Results.BadRequest(new { error = "too_large" });
            var tz = Push.WorkoutReminderService.FindZone(req.TimeZone);

            var catalog = db.Exercises.Include(e => e.MuscleGroup).AsNoTracking().ToList();
            var catalogNames = catalog.Select(e => e.Name).ToList();
            var existingStarts = db.WorkoutSessions.Where(s => s.UserId == userId).Select(s => s.StartedAt).ToList();
            bool Exists(DateTime startUtc) => existingStarts.Any(e => Math.Abs((e - startUtc).TotalMinutes) <= 2);

            var nameMap = new Dictionary<string, (int Id, string Name, string Group, bool Matched)>(StringComparer.OrdinalIgnoreCase);
            (int Id, string Name, string Group, bool Matched) Resolve(string name)
            {
                if (nameMap.TryGetValue(name, out var hit)) return hit;
                var match = Import.ExerciseNameMatcher.Match(name, catalogNames);
                var ex = match is null ? null : catalog.FirstOrDefault(c => string.Equals(c.Name, match, StringComparison.OrdinalIgnoreCase));
                var r = ex is not null
                    ? (ex.Id, ex.Name, ex.MuscleGroup?.Name ?? Import.ExerciseNameMatcher.GuessGroup(name), true)
                    : (0, name, Import.ExerciseNameMatcher.GuessGroup(name), false);
                nameMap[name] = r;
                return r;
            }

            var toSave = new List<WorkoutSession>();
            var duplicates = 0;
            var sets = 0;
            foreach (var s in sessions)
            {
                var startUtc = LocalToUtc(s.StartLocal, tz);
                if (Exists(startUtc) || toSave.Any(x => Math.Abs((x.StartedAt - startUtc).TotalMinutes) <= 2)) { duplicates++; continue; }
                var endUtc = LocalToUtc(s.EndLocal, tz);
                if (endUtc <= startUtc) endUtc = startUtc.AddHours(1);
                var logs = new List<WorkoutExerciseLog>();
                foreach (var e in s.Exercises.Where(e => e.Sets.Count > 0))
                {
                    var r = Resolve(e.Name);
                    sets += e.Sets.Count;
                    logs.Add(new WorkoutExerciseLog
                    {
                        ExerciseId = r.Id,
                        ExerciseName = r.Name.Length > 200 ? r.Name[..200] : r.Name,
                        MuscleGroupName = r.Group,
                        Sets = e.Sets.Count,
                        Reps = e.Sets[0].Reps,
                        Weight = (decimal)Math.Round(e.Sets.Max(x => x.Weight), 2),
                        SetDetails = JsonSerializer.Serialize(e.Sets.Select(x => x.Rir is int rir
                            ? (object)new { reps = x.Reps, weight = x.Weight, rir }
                            : new { reps = x.Reps, weight = x.Weight })),
                    });
                }
                toSave.Add(new WorkoutSession
                {
                    UserId = userId, Day = s.StartLocal.DayOfWeek, StartedAt = startUtc, CompletedAt = endUtc, ExerciseLogs = logs,
                });
            }

            var exerciseNames = toSave.SelectMany(x => x.ExerciseLogs).Select(l => l.ExerciseName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var unmatched = nameMap.Where(kv => !kv.Value.Matched).Select(kv => kv.Key).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            if (!req.DryRun && toSave.Count > 0)
            {
                db.WorkoutSessions.AddRange(toSave);
                db.SaveChanges();
            }
            return Results.Ok(new
            {
                format = parsed.Format,
                imported = !req.DryRun,
                sessions = toSave.Count,
                duplicates,
                sets,
                exercises = exerciseNames,
                matched = nameMap.Count(kv => kv.Value.Matched),
                unmatched,
                warmupsSkipped = parsed.SkippedWarmups,
                from = toSave.Count > 0 ? toSave.Min(x => x.StartedAt) : (DateTime?)null,
                to = toSave.Count > 0 ? toSave.Max(x => x.StartedAt) : (DateTime?)null,
            });
        })
        .WithName("ImportWorkouts")
        .RequireAuthorization();
    }

    // -- Objetivos (levantar X kg / llegar a una medida) --
    private static readonly Dictionary<string, Func<BodyMeasurement, decimal?>> GoalMeasureFields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["weight"] = m => m.Weight, ["bodyFat"] = m => m.BodyFat, ["waist"] = m => m.Waist,
        ["chest"] = m => m.Chest, ["hips"] = m => m.Hips, ["neck"] = m => m.Neck,
        ["bicepLeft"] = m => m.BicepLeft, ["bicepRight"] = m => m.BicepRight,
        ["thighLeft"] = m => m.ThighLeft, ["thighRight"] = m => m.ThighRight,
        ["calfLeft"] = m => m.CalfLeft, ["calfRight"] = m => m.CalfRight,
    };

    private const int MaxGoalsPerUser = 20;

    /// <summary>Heaviest weight actually lifted (≥1 rep) on this exercise, from every logged set.</summary>
    public static double? BestLift(FitCycleDbContext db, int userId, string exerciseName)
    {
        var lower = exerciseName.Trim().ToLower();
        var logs = db.WorkoutExerciseLogs
            .Where(l => l.WorkoutSession!.UserId == userId && l.ExerciseName.ToLower() == lower)
            .Select(l => new { l.Weight, l.Reps, l.SetDetails })
            .ToList();
        double? best = null;
        void Consider(double w) { if (w > 0 && (best is null || w > best)) best = w; }
        foreach (var log in logs)
        {
            var hadDetails = false;
            if (!string.IsNullOrWhiteSpace(log.SetDetails))
            {
                try
                {
                    using var doc = JsonDocument.Parse(log.SetDetails);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                        foreach (var set in doc.RootElement.EnumerateArray())
                        {
                            hadDetails = true;
                            var reps = ReadNumber(set, "reps");
                            // A timed set (farmer walk with 32 kg for 40 s) lifted the weight too.
                            if (reps is not null && reps < 1 && !(ReadNumber(set, "secs") > 0)) continue;
                            if (ReadNumber(set, "weight") is double w) Consider(w);
                        }
                }
                catch (JsonException) { /* fall back to the log's summary weight */ }
            }
            if (!hadDetails && log.Reps > 0) Consider((double)log.Weight);
        }
        return best;
    }

    /// <summary>Epley estimate: 1RM ≈ w·(1 + r/30); a single rep is the weight itself. 1 decimal.</summary>
    public static double Epley(double weight, int reps) =>
        reps <= 1 ? Math.Round(weight, 1) : Math.Round(weight * (1 + reps / 30.0), 1);

    /// <summary>
    /// The set of one logged exercise with the highest estimated 1RM (1–15 reps, weight &gt; 0).
    /// Falls back to the log's summary weight/reps for legacy rows without set details.
    /// </summary>
    public static (double E1rm, double Weight, int Reps)? BestSetOneRm(string? setDetails, int logReps, double logWeight)
    {
        (double, double, int)? best = null;
        foreach (var (w, r) in WeightedSets(setDetails, logReps, logWeight))
        {
            if (r > 15) continue;
            var e = Epley(w, r);
            if (best is null || e > best.Value.Item1) best = (e, w, r);
        }
        return best;
    }

    /// <summary>
    /// Every set of one logged exercise with weight &gt; 0 and ≥ 1 rep (weight = added weight + "bw"
    /// body weight when the set carries it) (timed sets carry no reps
    /// and stay out). Falls back to the log's summary weight/reps for legacy rows without details.
    /// </summary>
    public static List<(double Weight, int Reps)> WeightedSets(string? setDetails, int logReps, double logWeight)
    {
        var sets = new List<(double, int)>();
        var hadDetails = false;
        if (!string.IsNullOrWhiteSpace(setDetails))
        {
            try
            {
                using var doc = JsonDocument.Parse(setDetails);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    foreach (var set in doc.RootElement.EnumerateArray())
                    {
                        hadDetails = true;
                        if (ReadNumber(set, "weight") is double w && ReadNumber(set, "reps") is double r)
                        {
                            // Body-weight exercises (pull-ups, dips…) store the day's body weight as "bw":
                            // their load is that plus the added weight.
                            if (ReadNumber(set, "bw") is double bw && bw > 0) w += bw;
                            var reps = (int)Math.Round(r);
                            if (w > 0 && reps >= 1) sets.Add((w, reps));
                        }
                    }
            }
            catch (JsonException) { /* fall back to the log's summary */ }
        }
        if (!hadDetails && logWeight > 0 && logReps >= 1) sets.Add((logWeight, logReps));
        return sets;
    }

    /// <summary>Rep counts shown in the "records by reps" table.</summary>
    public static readonly int[] RepRecordTargets = [1, 3, 5, 8, 10, 12];

    /// <summary>
    /// For each target N: the heaviest weight lifted for AT LEAST N reps (a 100×5 set is also
    /// a 3-rep record). Ties → more reps, then the earliest date (when it was first done).
    /// </summary>
    public static List<(int Target, double Weight, int Reps, DateTime Date)> RepRecords(IEnumerable<(double Weight, int Reps, DateTime Date)> sets)
    {
        var all = sets.ToList();
        var result = new List<(int, double, int, DateTime)>();
        foreach (var n in RepRecordTargets)
        {
            var best = all.Where(s => s.Reps >= n)
                .OrderByDescending(s => s.Weight).ThenByDescending(s => s.Reps).ThenBy(s => s.Date)
                .Select(s => ((double, int, DateTime)?)(s.Weight, s.Reps, s.Date))
                .FirstOrDefault();
            if (best is { } b) result.Add((n, b.Item1, b.Item2, b.Item3));
        }
        return result;
    }

    private static double? ReadNumber(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number) return v.GetDouble();
        if (v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString()?.Replace(',', '.'),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
        return null;
    }

    private static double? LatestMeasure(List<BodyMeasurement> measurementsNewestFirst, string field)
    {
        var get = GoalMeasureFields[field];
        foreach (var m in measurementsNewestFirst)
            if (get(m) is decimal v && v > 0) return (double)v;
        return null;
    }

    private static double? CurrentGoalValue(FitCycleDbContext db, int userId, GoalEntity g, List<BodyMeasurement> measurements) =>
        g.Kind == "lift" ? BestLift(db, userId, g.ExerciseName ?? "") : LatestMeasure(measurements, g.Field ?? "weight");

    private static void MapGoals(WebApplication app)
    {
        static int Uid(ClaimsPrincipal user) => int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

        // List with live progress. Marks goals achieved the first time the real logs reach the
        // target, and flags each newly achieved one ONCE (celebrate) so the client can cheer.
        app.MapGet("/goals", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var goals = db.Goals.Where(g => g.UserId == userId).ToList();
            var measurements = goals.Any(g => g.Kind == "measure")
                ? db.BodyMeasurements.Where(m => m.UserId == userId).OrderByDescending(m => m.MeasuredAt).ToList()
                : [];
            var views = new List<object>();
            foreach (var g in goals.OrderBy(g => g.AchievedAt is not null).ThenBy(g => g.Deadline ?? DateTime.MaxValue).ThenBy(g => g.CreatedAt))
            {
                var current = CurrentGoalValue(db, userId, g, measurements);
                if (g.Kind == "measure" && g.StartValue is null && current is not null) g.StartValue = current;

                bool reached;
                double progress;
                if (g.Kind == "lift")
                {
                    reached = current >= g.Target;
                    progress = current is double c ? Math.Clamp(c / g.Target, 0, 1) : 0;
                }
                else
                {
                    var start = g.StartValue ?? current;
                    var decreasing = start is double s0 && g.Target < s0;
                    reached = current is double c && (decreasing ? c <= g.Target : c >= g.Target);
                    progress = current is double cur && start is double st
                        ? (Math.Abs(st - g.Target) < 1e-9 ? 1 : Math.Clamp((st - cur) / (st - g.Target), 0, 1))
                        : 0;
                }
                if (reached && g.AchievedAt is null) g.AchievedAt = DateTime.UtcNow;
                var celebrate = g.AchievedAt is not null && !g.Celebrated;
                if (celebrate) g.Celebrated = true;
                views.Add(new
                {
                    id = g.Id, kind = g.Kind, exerciseName = g.ExerciseName, field = g.Field,
                    target = g.Target, startValue = g.StartValue, current,
                    progress = g.AchievedAt is not null ? 1 : Math.Round(progress, 4),
                    deadline = g.Deadline, createdAt = g.CreatedAt, achievedAt = g.AchievedAt, celebrate,
                });
            }
            db.SaveChanges();
            return Results.Ok(views);
        })
        .WithName("GetGoals")
        .RequireAuthorization();

        // Exercises to pick from: the ones you've actually logged first (most frequent), then the catalog.
        app.MapGet("/goals/exercise-options", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var logged = db.WorkoutExerciseLogs
                .Where(l => l.WorkoutSession!.UserId == userId && l.ExerciseName != "")
                .GroupBy(l => l.ExerciseName)
                .Select(grp => new { name = grp.Key, count = grp.Count() })
                .OrderByDescending(x => x.count)
                .Select(x => x.name)
                .ToList();
            var seen = new HashSet<string>(logged, StringComparer.OrdinalIgnoreCase);
            var catalog = db.Exercises.Select(e => e.Name).ToList()
                .Where(n => !string.IsNullOrWhiteSpace(n) && seen.Add(n))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return Results.Ok(new { logged, catalog });
        })
        .WithName("GetGoalExerciseOptions")
        .RequireAuthorization();

        app.MapPost("/goals", (SaveGoalRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var kind = (req.Kind ?? "").Trim().ToLowerInvariant();
            if (kind is not ("lift" or "measure")) return Results.BadRequest(new { error = "Tipo de objetivo no válido." });
            if (req.Target is not (> 0 and <= 1000)) return Results.BadRequest(new { error = "El valor objetivo debe estar entre 0 y 1000." });
            if (db.Goals.Count(g => g.UserId == userId) >= MaxGoalsPerUser)
                return Results.BadRequest(new { error = $"Máximo {MaxGoalsPerUser} objetivos. Borra alguno cumplido." });

            var goal = new GoalEntity { UserId = userId, Kind = kind, Target = Math.Round(req.Target.Value, 2), CreatedAt = DateTime.UtcNow };
            if (kind == "lift")
            {
                var name = (req.ExerciseName ?? "").Trim();
                if (name.Length is 0 or > 200) return Results.BadRequest(new { error = "Elige un ejercicio." });
                goal.ExerciseName = name;
                goal.StartValue = BestLift(db, userId, name);
            }
            else
            {
                var field = GoalMeasureFields.Keys.FirstOrDefault(k => k.Equals(req.Field?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (field is null) return Results.BadRequest(new { error = "Medida no válida." });
                goal.Field = field;
                goal.StartValue = LatestMeasure(db.BodyMeasurements.Where(m => m.UserId == userId).OrderByDescending(m => m.MeasuredAt).ToList(), field);
            }
            goal.Deadline = req.Deadline?.Date;
            db.Goals.Add(goal);
            db.SaveChanges();
            return Results.Created($"/goals/{goal.Id}", new { id = goal.Id });
        })
        .WithName("CreateGoal")
        .RequireAuthorization();

        // Edit target / deadline. A new target re-opens the goal (it's re-checked on the next list).
        app.MapPut("/goals/{id:int}", (int id, SaveGoalRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var goal = db.Goals.FirstOrDefault(g => g.Id == id && g.UserId == userId);
            if (goal is null) return Results.NotFound();
            if (req.Target is not (> 0 and <= 1000)) return Results.BadRequest(new { error = "El valor objetivo debe estar entre 0 y 1000." });
            var target = Math.Round(req.Target.Value, 2);
            if (Math.Abs(target - goal.Target) > 1e-9)
            {
                goal.Target = target;
                goal.AchievedAt = null;
                goal.Celebrated = false;
            }
            goal.Deadline = req.Deadline?.Date;
            db.SaveChanges();
            return Results.Ok(new { id = goal.Id });
        })
        .WithName("UpdateGoal")
        .RequireAuthorization();

        app.MapDelete("/goals/{id:int}", (int id, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var goal = db.Goals.FirstOrDefault(g => g.Id == id && g.UserId == userId);
            if (goal is null) return Results.NotFound();
            db.Goals.Remove(goal);
            db.SaveChanges();
            return Results.NoContent();
        })
        .WithName("DeleteGoal")
        .RequireAuthorization();
    }

    // -- Avisos push de fin de descanso (suenan con el móvil bloqueado) --
    // Only real browser push services: the server POSTs to the endpoint the client gives,
    // so anything else would let a user make the server call arbitrary URLs (SSRF).
    private static readonly string[] PushHostSuffixes =
        [".push.apple.com", "fcm.googleapis.com", "android.googleapis.com", ".push.services.mozilla.com", ".notify.windows.com"];

    public static bool IsAllowedPushEndpoint(string? endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort
        && PushHostSuffixes.Any(sfx => sfx.StartsWith('.')
            ? u.Host.EndsWith(sfx, StringComparison.OrdinalIgnoreCase)
            : u.Host.Equals(sfx, StringComparison.OrdinalIgnoreCase));

    private static string Clip(string? s, int max) => string.IsNullOrWhiteSpace(s) ? "" : (s.Length > max ? s[..max] : s).Trim();

    private static void MapRestPush(WebApplication app)
    {
        static int Uid(ClaimsPrincipal user) => int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

        app.MapGet("/push/vapid-public-key", (Push.VapidKeys vapid) => Results.Ok(new { publicKey = vapid.PublicKeyB64 }))
            .WithName("GetVapidPublicKey")
            .RequireAuthorization();

        // Upsert by endpoint: a device that logs in as another user moves to that user.
        app.MapPost("/push/subscribe", async (PushSubscribeRequest req, FitCycleDbContext db, ClaimsPrincipal user, ILoggerFactory lf) =>
        {
            if (!IsAllowedPushEndpoint(req.Endpoint)) return Results.BadRequest(new { error = "Servicio de notificaciones no admitido." });
            byte[] key, auth;
            try { key = Push.WebPushCrypto.FromB64Url(req.P256dh ?? ""); auth = Push.WebPushCrypto.FromB64Url(req.Auth ?? ""); }
            catch (FormatException) { return Results.BadRequest(new { error = "Claves de suscripción no válidas." }); }
            if (key.Length != 65 || key[0] != 0x04 || auth.Length != 16) return Results.BadRequest(new { error = "Claves de suscripción no válidas." });

            var userId = Uid(user);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint);
            if (sub is null)
            {
                sub = new PushSubscriptionEntity { Endpoint = req.Endpoint!, CreatedAt = DateTime.UtcNow };
                db.PushSubscriptions.Add(sub);
            }
            sub.UserId = userId;
            sub.P256dh = req.P256dh!.Trim();
            sub.Auth = req.Auth!.Trim();
            await db.SaveChangesAsync();
            lf.CreateLogger("Push").LogInformation("[PUSH] device {Id} subscribed for user {User} via {Host}",
                sub.Id, userId, new Uri(sub.Endpoint).Host);
            return Results.Ok(new { id = sub.Id });
        })
        .WithName("PushSubscribe")
        .RequireAuthorization();

        app.MapPost("/push/unsubscribe", async (PushEndpointRequest req, FitCycleDbContext db, Push.RestPushScheduler scheduler, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint && s.UserId == userId);
            if (sub is not null)
            {
                scheduler.Cancel(sub.Id);
                db.PushSubscriptions.Remove(sub);
                await db.SaveChangesAsync();
            }
            return Results.NoContent();
        })
        .WithName("PushUnsubscribe")
        .RequireAuthorization();

        // Start (or restart) the rest-over notice for this device. 404 = not subscribed
        // here (e.g. the subscription expired) — the client re-subscribes and retries.
        app.MapPost("/push/rest", async (PushRestRequest req, FitCycleDbContext db, Push.RestPushScheduler scheduler, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint && s.UserId == userId);
            if (sub is null) return Results.NotFound();
            if (req.Seconds is < 1 or > 1800) return Results.BadRequest(new { error = "Duración de descanso no válida." });
            var payload = JsonSerializer.Serialize(new
            {
                title = Clip(req.Title, 80) is { Length: > 0 } t ? t : "⏰",
                body = Clip(req.Body, 160),
                tag = "fc-rest",
                url = "/#workout",
            });
            var due = scheduler.Schedule(sub.Id, TimeSpan.FromSeconds(req.Seconds), payload);
            return Results.Ok(new { dueAt = due });
        })
        .WithName("ScheduleRestPush")
        .RequireAuthorization();

        app.MapPost("/push/rest/cancel", async (PushEndpointRequest req, FitCycleDbContext db, Push.RestPushScheduler scheduler, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint && s.UserId == userId);
            if (sub is not null) scheduler.Cancel(sub.Id);
            return Results.NoContent();
        })
        .WithName("CancelRestPush")
        .RequireAuthorization();

        // "Send a test" from Account: proves the whole chain (permission, keys, push service).
        app.MapPost("/push/test", async (PushTestRequest req, FitCycleDbContext db, Push.RestPushScheduler scheduler, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = Uid(user);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint && s.UserId == userId, ct);
            if (sub is null) return Results.NotFound();
            var payload = JsonSerializer.Serialize(new { title = Clip(req.Title, 80), body = Clip(req.Body, 160), tag = "fc-test", url = "/#account" });
            var result = await scheduler.SendAsync(sub.Id, payload, ct);
            return result == Push.PushResult.Sent
                ? Results.Ok(new { sent = true })
                : Results.Json(new { error = result == Push.PushResult.Gone ? "La suscripción ha caducado." : "El servicio de notificaciones no respondió." }, statusCode: 502);
        })
        .WithName("TestPush")
        .RequireAuthorization();

        // Daily "today's workout" reminder (sent by Push.WorkoutReminderService).
        app.MapGet("/push/reminder", async (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var r = await db.WorkoutReminders.FindAsync(Uid(user));
            return Results.Ok(new { enabled = r?.Enabled ?? false, time = r?.Time ?? "18:00", timeZone = r?.TimeZone });
        })
        .WithName("GetWorkoutReminder")
        .RequireAuthorization();

        app.MapPut("/push/reminder", async (SaveReminderRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            if (!Push.WorkoutReminderService.TryParseTime(req.Time, out _))
                return Results.BadRequest(new { error = "Hora no válida (HH:mm)." });
            if (Push.WorkoutReminderService.FindZone(req.TimeZone) is null)
                return Results.BadRequest(new { error = "Zona horaria no válida." });
            var userId = Uid(user);
            var r = await db.WorkoutReminders.FindAsync(userId);
            if (r is null) { r = new WorkoutReminderEntity { UserId = userId }; db.WorkoutReminders.Add(r); }
            // A new time (or switching it on) may still be ahead today: let it fire again.
            if (r.Time != req.Time || r.TimeZone != req.TimeZone || (req.Enabled && !r.Enabled)) r.LastHandledDate = null;
            r.Enabled = req.Enabled;
            r.Time = req.Time!;
            r.TimeZone = req.TimeZone!;
            r.Lang = req.Lang is "en" or "fr" ? req.Lang : "es";
            r.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { enabled = r.Enabled, time = r.Time, timeZone = r.TimeZone });
        })
        .WithName("SaveWorkoutReminder")
        .RequireAuthorization();

        // Sunday-evening weekly summary push (also sent by Push.WorkoutReminderService).
        app.MapGet("/push/weekly", async (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var r = await db.WorkoutReminders.FindAsync(Uid(user));
            return Results.Ok(new { enabled = r?.WeeklyEnabled ?? false });
        })
        .WithName("GetWeeklySummaryPush")
        .RequireAuthorization();

        app.MapPut("/push/weekly", async (SaveWeeklyPushRequest req, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            if (Push.WorkoutReminderService.FindZone(req.TimeZone) is null)
                return Results.BadRequest(new { error = "Zona horaria no válida." });
            var userId = Uid(user);
            var r = await db.WorkoutReminders.FindAsync(userId);
            if (r is null) { r = new WorkoutReminderEntity { UserId = userId }; db.WorkoutReminders.Add(r); }
            r.WeeklyEnabled = req.Enabled;
            r.TimeZone = req.TimeZone!;
            r.Lang = req.Lang is "en" or "fr" ? req.Lang : "es";
            r.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { enabled = r.WeeklyEnabled });
        })
        .WithName("SaveWeeklySummaryPush")
        .RequireAuthorization();

        // The week in review (Monday–Sunday, local time). date = any day of the week; default this week.
        app.MapGet("/workouts/week-summary", async (string? date, string? tz, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var zone = Push.WorkoutReminderService.FindZone(tz) ?? TimeZoneInfo.Utc;
            var today = Summaries.WeeklySummary.LocalDate(DateTime.UtcNow, zone);
            var day = DateOnly.TryParseExact(date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : today;
            if (day > today) day = today;
            var monday = Summaries.WeeklySummary.MondayOf(day);
            return Results.Ok(await Summaries.WeeklySummary.LoadAsync(db, Uid(user), zone, monday, today));
        })
        .WithName("GetWeekSummary")
        .RequireAuthorization();
    }
}

public record SaveGoalRequest(string? Kind, string? ExerciseName, string? Field, double? Target, DateTime? Deadline);
public record PushSubscribeRequest(string? Endpoint, string? P256dh, string? Auth);
public record PushEndpointRequest(string? Endpoint);
public record PushRestRequest(string? Endpoint, int Seconds, string? Title, string? Body);
public record PushTestRequest(string? Endpoint, string? Title, string? Body);
public record SaveWeeklyPushRequest(bool Enabled, string? TimeZone, string? Lang);
public record SaveReminderRequest(bool Enabled, string? Time, string? TimeZone, string? Lang);
public record ImportWorkoutsRequest(string? Csv, string? Unit, string? TimeZone, bool DryRun);
