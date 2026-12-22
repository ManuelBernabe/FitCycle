using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using FitCycle.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Api.Endpoints;

/// <summary>
/// Share a routine by link. The owner makes a link to the whole week or one day; it holds a
/// snapshot without weights (each person lifts their own). Anyone signed in who opens the
/// link sees a preview and copies the days they pick into their own routine.
/// </summary>
public static class ShareEndpoints
{
    public const int MaxLinksPerUser = 30;
    private const int CodeLength = 10;
    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static WebApplication MapShareEndpoints(this WebApplication app)
    {
        static int Uid(ClaimsPrincipal user) => int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

        // -- Make a link (whole week, or one day) --
        app.MapPost("/routines/share", async (CreateShareRequest req, IRoutineRepository repo, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            if (req.Day is < 0 or > 6) return Results.BadRequest(new { error = "bad_day" });

            var week = repo.GetWeekRoutine(userId);
            var source = (week?.Days ?? [])
                .Where(d => req.Day is null || (int)d.Day == req.Day)
                .Where(d => d.Exercises.Count > 0)
                .ToList();
            if (source.Count == 0) return Results.BadRequest(new { error = "empty" });

            var names = db.Exercises.AsNoTracking().ToDictionary(e => e.Id, e => (e.Name, e.MuscleGroupId));
            var days = source.OrderBy(d => ((int)d.Day + 6) % 7).Select(d => Snapshot(d, names)).ToList();
            var data = JsonSerializer.Serialize(days, Json);

            // The same routine shared again gives back the same link instead of piling up copies.
            var existing = await db.SharedRoutines
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Day == req.Day && s.DataJson == data);
            if (existing is not null) return Results.Ok(new { code = existing.Code, reused = true });

            if (await db.SharedRoutines.CountAsync(s => s.UserId == userId) >= MaxLinksPerUser)
                return Results.BadRequest(new { error = "too_many" });

            var entity = new SharedRoutineEntity
            {
                Code = await NewCodeAsync(db),
                UserId = userId,
                Day = req.Day,
                DataJson = data,
                CreatedAt = DateTime.UtcNow,
            };
            db.SharedRoutines.Add(entity);
            await db.SaveChangesAsync();
            return Results.Ok(new { code = entity.Code, reused = false });
        })
        .WithName("ShareRoutine")
        .RequireAuthorization();

        // -- My links --
        app.MapGet("/routines/shares", async (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var rows = await db.SharedRoutines.AsNoTracking()
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();
            return Results.Ok(rows.Select(s =>
            {
                var days = Read(s.DataJson);
                return new
                {
                    code = s.Code,
                    day = s.Day,
                    createdAt = DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc),
                    importCount = s.ImportCount,
                    days = days.Count,
                    exercises = days.Sum(d => d.Exercises.Count),
                };
            }));
        })
        .WithName("MySharedRoutines")
        .RequireAuthorization();

        // -- Revoke a link --
        app.MapDelete("/routines/shares/{code}", async (string code, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = Uid(user);
            var row = await db.SharedRoutines.FirstOrDefaultAsync(s => s.Code == code && s.UserId == userId);
            if (row is null) return Results.NotFound(new { error = "not_found" });
            db.SharedRoutines.Remove(row);
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        })
        .WithName("RevokeSharedRoutine")
        .RequireAuthorization();

        // -- Preview a shared routine --
        app.MapGet("/share/{code}", async (string code, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var row = await db.SharedRoutines.AsNoTracking().FirstOrDefaultAsync(s => s.Code == code);
            if (row is null) return Results.NotFound(new { error = "not_found" });
            var owner = await db.Users.AsNoTracking().Where(u => u.Id == row.UserId).Select(u => u.Username).FirstOrDefaultAsync();
            return Results.Ok(new
            {
                code = row.Code,
                owner = owner ?? "",
                isMine = row.UserId == Uid(user),
                day = row.Day,
                createdAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),
                days = Read(row.DataJson),
            });
        })
        .WithName("GetSharedRoutine")
        .RequireAuthorization();

        // -- Copy it into my routine --
        app.MapPost("/share/{code}/import", async (string code, ImportShareRequest req, IRoutineRepository repo, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var row = await db.SharedRoutines.FirstOrDefaultAsync(s => s.Code == code);
            if (row is null) return Results.NotFound(new { error = "not_found" });

            var shared = Read(row.DataJson).ToDictionary(d => d.Day);
            var picks = req.Days ?? [];
            if (picks.Count == 0) return Results.BadRequest(new { error = "nothing_selected" });
            if (picks.Any(p => !shared.ContainsKey(p.From) || p.To is < 0 or > 6))
                return Results.BadRequest(new { error = "bad_day" });
            if (picks.Select(p => p.To).Distinct().Count() != picks.Count)
                return Results.BadRequest(new { error = "duplicate_day" });

            var userId = Uid(user);
            var byId = db.Exercises.AsNoTracking().ToDictionary(e => e.Id, e => e.Name);
            var byName = byId.GroupBy(kv => kv.Value, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Key, StringComparer.OrdinalIgnoreCase);

            // Exercises are a shared catalog, so the ids normally match; a deleted one is found by
            // name, or added back to the catalog.
            int? Resolve(int id, string name, int muscleGroupId, bool create)
            {
                if (id > 0 && byId.ContainsKey(id)) return id;
                if (!string.IsNullOrWhiteSpace(name) && byName.TryGetValue(name, out var found)) return found;
                if (!create || string.IsNullOrWhiteSpace(name)) return null;
                var added = repo.AddExercise(name, muscleGroupId > 0 ? muscleGroupId : 1);
                byId[added.Id] = added.Name;
                byName[added.Name] = added.Id;
                return added.Id;
            }

            int exercisesAdded = 0;
            try
            {
                foreach (var pick in picks)
                {
                    var d = shared[pick.From];
                    var inputs = d.Exercises.Select(e => new RoutineExerciseInput(
                        Resolve(e.ExerciseId, e.Name, e.MuscleGroupId, true)!.Value,
                        e.Sets, e.Reps, 0m, e.SetDetails, e.SupersetGroup, e.Notes,
                        e.AlternateExerciseId is int alt ? Resolve(alt, e.AlternateName, e.MuscleGroupId, false) : null,
                        e.RestSeconds, e.RepsMax)).ToList();
                    repo.SetDayRoutine((DayOfWeek)pick.To, d.MuscleGroups.Select(g => g.Id).ToList(), inputs, userId,
                        d.CardioType, d.CardioMinutes, d.AbsExercise, d.AbsSets, d.AbsReps);
                    exercisesAdded += inputs.Count;
                }
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }

            if (row.UserId != userId)
            {
                row.ImportCount++;
                await db.SaveChangesAsync();
            }
            return Results.Ok(new { days = picks.Count, exercises = exercisesAdded });
        })
        .WithName("ImportSharedRoutine")
        .RequireAuthorization();

        return app;
    }

    /// <summary>One day of the owner's routine as it goes in the link: stored exercise pair, no weights.</summary>
    public static SharedRoutineDay Snapshot(DayRoutine d, IReadOnlyDictionary<int, (string Name, int MuscleGroupId)> catalog)
    {
        string NameOf(int id, string fallback) => catalog.TryGetValue(id, out var c) ? c.Name : fallback;
        return new SharedRoutineDay(
            (int)d.Day,
            d.MuscleGroups.Select(g => new SharedRoutineGroup(g.Id, g.Name)).ToList(),
            d.Exercises.Select(e =>
            {
                // On a "B" week ExerciseId is the variant; BaseExerciseId is the stored main one.
                var id = e.BaseExerciseId > 0 ? e.BaseExerciseId : e.ExerciseId;
                var name = NameOf(id, e.ExerciseName);
                var mg = catalog.TryGetValue(id, out var c) ? c.MuscleGroupId : 0;
                var alt = e.AlternateExerciseId;
                return new SharedRoutineExercise(id, name, mg, e.MuscleGroupName, e.Sets, e.Reps,
                    StripWeights(e.SetDetails), e.SupersetGroup, e.Notes ?? "", e.RestSeconds,
                    alt, alt is int a ? NameOf(a, e.AlternateExerciseName) : "", e.RepsMax);
            }).ToList(),
            d.CardioType ?? "", d.CardioMinutes, d.AbsExercise ?? "", d.AbsSets, d.AbsReps);
    }

    /// <summary>Per-set details without "weight": reps, time, RIR, tempo and grip stay.</summary>
    public static string StripWeights(string? setDetails)
    {
        if (string.IsNullOrWhiteSpace(setDetails)) return "";
        try
        {
            if (JsonNode.Parse(setDetails) is not JsonArray arr) return "";
            foreach (var node in arr)
                if (node is JsonObject o) o.Remove("weight");
            return arr.ToJsonString();
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static List<SharedRoutineDay> Read(string json)
    {
        try { return JsonSerializer.Deserialize<List<SharedRoutineDay>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static async Task<string> NewCodeAsync(FitCycleDbContext db)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetString(CodeChars, CodeLength);
            if (!await db.SharedRoutines.AnyAsync(s => s.Code == code)) return code;
        }
    }
}

public record CreateShareRequest(int? Day);
public record ImportSharePick(int From, int To);
public record ImportShareRequest(List<ImportSharePick>? Days);

public record SharedRoutineGroup(int Id, string Name);
public record SharedRoutineExercise(int ExerciseId, string Name, int MuscleGroupId, string MuscleGroupName,
    int Sets, int Reps, string SetDetails, int SupersetGroup, string Notes, int? RestSeconds,
    int? AlternateExerciseId, string AlternateName, int? RepsMax = null);
public record SharedRoutineDay(int Day, List<SharedRoutineGroup> MuscleGroups, List<SharedRoutineExercise> Exercises,
    string CardioType, int CardioMinutes, string AbsExercise, int AbsSets, int AbsReps);
