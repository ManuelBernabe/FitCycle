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
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
        .RequireAuthorization();

        // -- Calendar: workouts per day in a date range --
        app.MapGet("/workouts/calendar", (DateTime? from, DateTime? to, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var rangeFrom = from ?? DateTime.UtcNow.AddMonths(-3);
            var rangeTo = to ?? DateTime.UtcNow.AddDays(1);

            var sessions = db.WorkoutSessions
                .Where(w => w.UserId == userId && w.CompletedAt >= rangeFrom && w.CompletedAt <= rangeTo)
                .Include(s => s.ExerciseLogs)
                .OrderBy(s => s.CompletedAt)
                .Select(s => new
                {
                    id = s.Id,
                    date = s.CompletedAt,
                    day = (int)s.Day,
                    exerciseCount = s.ExerciseLogs.Count,
                    muscleGroups = s.ExerciseLogs
                        .Select(l => l.MuscleGroupName)
                        .Where(m => !string.IsNullOrEmpty(m))
                        .Distinct()
                        .ToList()
                })
                .ToList();

            return Results.Ok(new { from = rangeFrom, to = rangeTo, sessions });
        })
        .WithName("GetWorkoutCalendar")
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
        .RequireAuthorization();

        app.MapGet("/workouts/last-weights/{day}", (int day, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            // Find the most recent completed workout for this day
            var lastSession = db.WorkoutSessions
                .Where(w => w.UserId == userId && w.Day == (DayOfWeek)day)
                .Include(s => s.ExerciseLogs)
                .OrderByDescending(s => s.CompletedAt)
                .FirstOrDefault();

            if (lastSession is null)
                return Results.Ok(new { exercises = Array.Empty<object>() });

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

            return Results.Ok(new { date = lastSession.CompletedAt, exercises = exerciseWeights });
        })
        .WithName("GetLastWeights")
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
        .RequireAuthorization();

        return app;
    }
}
