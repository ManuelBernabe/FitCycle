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

/// <summary>Muscle groups, exercises (images/videos), weekly routines, PDF import and templates.</summary>
public static class RoutineEndpoints
{
    public static WebApplication MapRoutineEndpoints(this WebApplication app, string uploadsRoot)
    {
        // -- Grupos musculares --
        app.MapGet("/musclegroups", (IRoutineRepository repo) =>
        {
            return Results.Ok(repo.GetAllMuscleGroups());
        })
        .WithName("GetMuscleGroups")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Ejercicios --
        app.MapGet("/exercises", (int? muscleGroupId, IRoutineRepository repo) =>
        {
            return Results.Ok(repo.GetExercises(muscleGroupId));
        })
        .WithName("GetExercises")
        .WithOpenApi()
        .RequireAuthorization();

        app.MapPost("/exercises", (CreateExerciseRequest request, IRoutineRepository repo) =>
        {
            try
            {
                var exercise = repo.AddExercise(request.Name, request.MuscleGroupId);
                return Results.Created($"/exercises/{exercise.Id}", exercise);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("CreateExercise")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Subir imagen para un ejercicio --
        app.MapPost("/exercises/{id:int}/image", async (int id, HttpRequest request, IRoutineRepository repo) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data." });

            var form = await request.ReadFormAsync();
            var file = form.Files["image"] ?? form.Files.FirstOrDefault();
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { error = "No se proporcionó imagen." });

            if (file.Length > 5 * 1024 * 1024)
                return Results.BadRequest(new { error = "La imagen excede 5 MB." });

            var allowed = new[] { "image/jpeg", "image/png", "image/webp", "image/gif" };
            if (!allowed.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
                return Results.BadRequest(new { error = "Formato no soportado. Usa JPG, PNG, WEBP o GIF." });

            var ext = file.ContentType switch
            {
                "image/png" => ".png",
                "image/webp" => ".webp",
                "image/gif" => ".gif",
                _ => ".jpg"
            };

            var fileName = $"ex_{id}_{DateTime.UtcNow:yyyyMMddHHmmss}{ext}";
            var filePath = Path.Combine(uploadsRoot, fileName);

            await using (var fs = File.Create(filePath))
                await file.CopyToAsync(fs);

            var url = $"/uploads/{fileName}";
            var updated = repo.SetExerciseImageUrl(id, url);
            if (updated == null)
            {
                try { File.Delete(filePath); } catch { /* best-effort cleanup */ }
                return Results.NotFound(new { error = "Ejercicio no encontrado." });
            }

            return Results.Ok(updated);
        })
        .WithName("UploadExerciseImage")
        .WithOpenApi()
        .RequireAuthorization()
        .DisableAntiforgery();

        // -- Set YouTube demo video URL for an exercise --
        app.MapPut("/exercises/{id:int}/video", (int id, SetVideoRequest request, IRoutineRepository repo) =>
        {
            var url = (request.VideoUrl ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(url))
            {
                if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                    !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    return Results.BadRequest(new { error = "La URL debe empezar por http(s)://" });
                if (url.Length > 500)
                    return Results.BadRequest(new { error = "URL demasiado larga." });
            }
            var updated = repo.SetExerciseVideoUrl(id, url);
            return updated != null ? Results.Ok(updated) : Results.NotFound();
        })
        .WithName("SetExerciseVideo")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Rutina semanal --
        app.MapGet("/routines", (IRoutineRepository repo, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            return Results.Ok(repo.GetWeekRoutine(userId));
        })
        .WithName("GetWeekRoutine")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Rutina de un día --
        app.MapGet("/routines/{day}", (DayOfWeek day, IRoutineRepository repo, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            return Results.Ok(repo.GetDayRoutine(day, userId));
        })
        .WithName("GetDayRoutine")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Actualizar rutina de un día --
        app.MapPut("/routines/{day}", (DayOfWeek day, UpdateDayRoutineRequest request, IRoutineRepository repo, ClaimsPrincipal user) =>
        {
            try
            {
                var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                var exercises = request.Exercises ?? [];
                var result = repo.SetDayRoutine(day, request.MuscleGroupIds, exercises, userId,
                    request.CardioType ?? "", request.CardioMinutes, request.AbsExercise ?? "", request.AbsSets, request.AbsReps);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("UpdateDayRoutine")
        .WithOpenApi()
        .RequireAuthorization();

        // -- Importar rutinas desde PDF (solo Superuser) --
        app.MapPost("/routines/import-pdf", async (HttpRequest request, IPdfImportService importService, ILogger<Program> logger) =>
        {
            try
            {
                var form = await request.ReadFormAsync();
                var file = form.Files["pdf"];
                if (file == null)
                    return Results.BadRequest(new { error = "No se proporcionó archivo PDF." });

                // iOS uploads a 0-byte placeholder when the PDF isn't downloaded from iCloud.
                if (file.Length == 0)
                    return Results.BadRequest(new { error = "El archivo llegó vacío (0 KB). Descarga el PDF en la app Archivos (ábrelo una vez) y vuelve a intentarlo." });

                if (file.Length > 10 * 1024 * 1024)
                    return Results.BadRequest(new { error = "El archivo excede el límite de 10 MB." });

                if (!int.TryParse(form["userId"].ToString(), out var targetUserId) || targetUserId <= 0)
                    return Results.BadRequest(new { error = "userId inválido." });

                var language = form["language"].ToString();
                if (string.IsNullOrWhiteSpace(language)) language = "es";

                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                var result = await importService.ImportFromPdfAsync(ms.ToArray(), targetUserId, language);

                return result.Success ? Results.Ok(result) : Results.BadRequest(result);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error importing PDF");
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("ImportPdfRoutine")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove")
        .DisableAntiforgery();

        // -- Debug: ver texto extraído del PDF --
        // -- Diagnose PDF: run parser + AI without saving so we can see what each found --
        app.MapPost("/routines/diagnose-pdf", async (HttpRequest request, IPdfImportService importService) =>
        {
            var form = await request.ReadFormAsync();
            var file = form.Files["pdf"];
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { error = "No se proporcionó archivo PDF." });

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var diag = await importService.DiagnosePdfAsync(ms.ToArray());

            // Build a compact summary that's easy to read
            var summary = new
            {
                textLength = diag.PdfTextLength,
                aiProvider = diag.AiProvider,
                aiError = diag.AiError,
                localError = diag.LocalError,
                localSummary = diag.LocalRoutines.Select(r => new
                {
                    day = r.DayOfWeek,
                    muscleGroups = r.MuscleGroups,
                    exerciseCount = r.Exercises.Count,
                    exercises = r.Exercises
                }).ToList(),
                aiSummary = diag.AiRoutines.Select(r => new
                {
                    day = r.DayOfWeek,
                    muscleGroups = r.MuscleGroups,
                    exerciseCount = r.Exercises.Count,
                    exercises = r.Exercises
                }).ToList(),
                aiRawResponseSnippet = diag.AiRawResponse != null && diag.AiRawResponse.Length > 4000
                    ? diag.AiRawResponse[..4000] + "...[truncated]"
                    : diag.AiRawResponse,
            };
            return Results.Ok(summary);
        })
        .WithName("DiagnosePdf")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove")
        .DisableAntiforgery();

        app.MapPost("/routines/debug-pdf", async (HttpRequest request, IPdfImportService importService) =>
        {
            var form = await request.ReadFormAsync();
            var file = form.Files["pdf"];
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { error = "No se proporcionó archivo PDF." });

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var text = importService.ExtractTextFromPdf(ms.ToArray());
            var linesList = text.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            var diaLines = linesList.Where(l =>
                System.Text.RegularExpressions.Regex.IsMatch(l, @"D[IÍ]A", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                .Select(l => l.Trim()).ToList();

            return Results.Ok(new
            {
                totalLines = linesList.Count,
                totalChars = text.Length,
                diaLines,
                first100Lines = linesList.Take(100).Select(l => l.Trim()).ToList(),
                fullText = text.Length <= 20000 ? text : text[..20000] + "... (truncated)"
            });
        })
        .WithName("DebugPdfText")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove")
        .DisableAntiforgery();

        // -- Admin: AI-powered fallback to fill in real images for user-created exercises --
        app.MapPost("/admin/exercises/auto-populate-images", async (IExerciseImageAutoFiller filler) =>
        {
            var count = await filler.AutoPopulateImagesAsync();
            return Results.Ok(new { updated = count });
        })
        .WithName("AutoPopulateExerciseImages")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        // -- Copiar rutinas de un usuario a otro (solo Superuser) --
        app.MapPost("/routines/copy", (CopyRoutinesRequest req, IRoutineRepository repo) =>
        {
            if (req.SourceUserId == req.TargetUserId)
                return Results.BadRequest(new { error = "El usuario origen y destino no pueden ser el mismo." });

            var sourceWeek = repo.GetWeekRoutine(req.SourceUserId);
            var days = sourceWeek?.Days ?? [];

            if (days.Count == 0)
                return Results.BadRequest(new { error = "El usuario origen no tiene rutinas." });

            int copiedDays = 0;
            foreach (var day in days)
            {
                var muscleGroupIds = day.MuscleGroups.Select(g => g.Id).ToList();
                var exercises = day.Exercises.Select(e => new RoutineExerciseInput(
                    e.ExerciseId, e.Sets, e.Reps, e.Weight,
                    e.SetDetails ?? "", e.SupersetGroup, e.Notes ?? ""
                )).ToList();

                if (muscleGroupIds.Count > 0 || exercises.Count > 0)
                {
                    repo.SetDayRoutine(day.Day, muscleGroupIds, exercises, req.TargetUserId);
                    copiedDays++;
                }
            }

            return Results.Ok(new { success = true, message = $"Se copiaron {copiedDays} días de rutinas." });
        })
        .WithName("CopyRoutines")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        // -- Plantillas de rutinas (solo Superuser) --
        app.MapGet("/templates", (FitCycleDbContext db) =>
        {
            var templates = db.RoutineTemplates
                .OrderByDescending(t => t.CreatedAt)
                .Select(t => new
                {
                    t.Id, t.Name, t.Description, t.CreatedAt, t.CreatedByUserId,
                    t.RoutineDataJson
                })
                .ToList();
            return Results.Ok(templates);
        })
        .WithName("GetTemplates")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        app.MapPost("/templates", (SaveTemplateRequest req, IRoutineRepository repo, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var currentUserId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var week = repo.GetWeekRoutine(req.SourceUserId);
            var days = week?.Days ?? [];

            if (!days.Any(d => d.Exercises.Count > 0))
                return Results.BadRequest(new { error = "El usuario no tiene rutinas configuradas." });

            var json = JsonSerializer.Serialize(week);

            var template = new RoutineTemplateEntity
            {
                Name = req.Name,
                Description = req.Description ?? "",
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = currentUserId,
                RoutineDataJson = json
            };

            db.RoutineTemplates.Add(template);
            db.SaveChanges();

            return Results.Ok(new { success = true, id = template.Id, message = "Plantilla guardada." });
        })
        .WithName("SaveTemplate")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        app.MapDelete("/templates/{id}", (int id, FitCycleDbContext db) =>
        {
            var template = db.RoutineTemplates.Find(id);
            if (template is null)
                return Results.NotFound(new { error = "Plantilla no encontrada." });

            db.RoutineTemplates.Remove(template);
            db.SaveChanges();
            return Results.Ok(new { success = true, message = "Plantilla eliminada." });
        })
        .WithName("DeleteTemplate")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        app.MapPost("/templates/{id}/apply", (int id, ApplyTemplateRequest req, FitCycleDbContext db, IRoutineRepository repo) =>
        {
            var template = db.RoutineTemplates.Find(id);
            if (template is null)
                return Results.NotFound(new { error = "Plantilla no encontrada." });

            // Use case-insensitive deserialization for robustness
            var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var week = JsonSerializer.Deserialize<WeekRoutine>(template.RoutineDataJson, jsonOpts);
            if (week?.Days is null || week.Days.Count == 0)
                return Results.BadRequest(new { error = "La plantilla no contiene rutinas." });

            int copiedDays = 0;
            int totalExercises = 0;
            var details = new List<string>();

            foreach (var day in week.Days)
            {
                var muscleGroupIds = day.MuscleGroups.Select(g => g.Id).ToList();
                var exercises = day.Exercises.Select(e =>
                {
                    // Ensure exercise exists in DB, find by name or create
                    var exerciseId = e.ExerciseId;
                    if (!db.Exercises.Any(ex => ex.Id == exerciseId))
                    {
                        var existing = db.Exercises.FirstOrDefault(ex => ex.Name == e.ExerciseName);
                        if (existing != null)
                        {
                            exerciseId = existing.Id;
                        }
                        else
                        {
                            var mgId = muscleGroupIds.FirstOrDefault();
                            if (mgId == 0) mgId = 1;
                            var newEx = repo.AddExercise(e.ExerciseName, mgId);
                            exerciseId = newEx.Id;
                        }
                    }
                    return new RoutineExerciseInput(exerciseId, e.Sets, e.Reps, e.Weight,
                        e.SetDetails ?? "", e.SupersetGroup, e.Notes ?? "");
                }).ToList();

                if (muscleGroupIds.Count > 0 || exercises.Count > 0)
                {
                    repo.SetDayRoutine(day.Day, muscleGroupIds, exercises, req.TargetUserId,
                        day.CardioType ?? "", day.CardioMinutes, day.AbsExercise ?? "", day.AbsSets, day.AbsReps);
                    copiedDays++;
                    totalExercises += exercises.Count;
                    details.Add($"{day.Day}: {exercises.Count} ejercicios");
                }
            }

            if (copiedDays == 0)
                return Results.BadRequest(new { error = "La plantilla no contiene ejercicios para copiar." });

            return Results.Ok(new { success = true, message = $"Plantilla aplicada: {copiedDays} días, {totalExercises} ejercicios a usuario #{req.TargetUserId}.", details });
        })
        .WithName("ApplyTemplate")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        // Debug: inspect template data
        app.MapGet("/templates/{id}/debug", (int id, FitCycleDbContext db) =>
        {
            var template = db.RoutineTemplates.Find(id);
            if (template is null)
                return Results.NotFound(new { error = "Not found" });

            var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var week = JsonSerializer.Deserialize<WeekRoutine>(template.RoutineDataJson, jsonOpts);

            var dayInfo = week?.Days?.Select(d => new
            {
                Day = d.Day.ToString(),
                MuscleGroups = d.MuscleGroups.Select(g => new { g.Id, g.Name }).ToList(),
                ExerciseCount = d.Exercises.Count,
                Exercises = d.Exercises.Select(e => new { e.ExerciseId, e.ExerciseName, e.Sets, e.Reps, e.Weight }).ToList()
            }).ToList();

            return Results.Ok(new { template.Id, template.Name, rawJsonLength = template.RoutineDataJson.Length, days = dayInfo });
        })
        .WithName("DebugTemplate")
        .WithOpenApi()
        .RequireAuthorization("AdminOrAbove");

        return app;
    }
}
