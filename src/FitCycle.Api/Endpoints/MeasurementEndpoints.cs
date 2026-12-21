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

/// <summary>Body measurements.</summary>
public static class MeasurementEndpoints
{
    public static WebApplication MapMeasurementEndpoints(this WebApplication app)
    {
        // -- Medidas corporales --
        app.MapGet("/measurements", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var measurements = db.BodyMeasurements
                .Where(m => m.UserId == userId)
                .OrderByDescending(m => m.MeasuredAt)
                .Take(50)
                .ToList();
            return Results.Ok(measurements);
        })
        .WithName("GetMeasurements")
        .RequireAuthorization();

        app.MapPost("/measurements", (SaveMeasurementRequest request, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var measurement = new BodyMeasurement
            {
                UserId = userId,
                MeasuredAt = request.MeasuredAt ?? DateTime.UtcNow,
                Weight = request.Weight,
                Height = request.Height,
                Chest = request.Chest,
                Waist = request.Waist,
                Hips = request.Hips,
                BicepLeft = request.BicepLeft,
                BicepRight = request.BicepRight,
                ThighLeft = request.ThighLeft,
                ThighRight = request.ThighRight,
                CalfLeft = request.CalfLeft,
                CalfRight = request.CalfRight,
                Neck = request.Neck,
                BodyFat = request.BodyFat,
                Notes = request.Notes
            };
            db.BodyMeasurements.Add(measurement);
            db.SaveChanges();
            return Results.Created($"/measurements/{measurement.Id}", measurement);
        })
        .WithName("SaveMeasurement")
        .RequireAuthorization();

        app.MapDelete("/measurements/{id}", (int id, FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            var measurement = db.BodyMeasurements.FirstOrDefault(m => m.Id == id && m.UserId == userId);
            if (measurement is null) return Results.NotFound();
            db.BodyMeasurements.Remove(measurement);
            db.SaveChanges();
            return Results.Ok(new { message = "Medida eliminada." });
        })
        .WithName("DeleteMeasurement")
        .RequireAuthorization();

        // -- Progress photos (private: never under /uploads, always owner-checked) --
        app.MapGet("/progress-photos", (FitCycleDbContext db, ClaimsPrincipal user) =>
        {
            var userId = CurrentUserId(user);
            var photos = db.ProgressPhotos
                .Where(p => p.UserId == userId)
                .OrderByDescending(p => p.TakenAt).ThenBy(p => p.Pose)
                .Select(p => new { p.Id, p.TakenAt, p.Pose, p.SizeBytes })
                .ToList();
            return Results.Ok(photos);
        })
        .WithName("GetProgressPhotos")
        .RequireAuthorization();

        app.MapPost("/progress-photos", async (HttpRequest request, FitCycleDbContext db, ProgressPhotoStore store, ClaimsPrincipal user) =>
        {
            var userId = CurrentUserId(user);
            if (!request.HasFormContentType) return Results.BadRequest(new { error = "Se esperaba un formulario multipart." });
            var form = await request.ReadFormAsync();
            var file = form.Files["image"];
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "Falta la imagen." });
            if (file.Length > ProgressPhotoStore.MaxImageBytes) return Results.BadRequest(new { error = "La imagen es demasiado grande (máx. 8 MB)." });

            var pose = (form["pose"].ToString() ?? "").Trim().ToLowerInvariant();
            if (!ProgressPhotoStore.Poses.Contains(pose)) pose = "front";
            var takenAt = DateTime.TryParse(form["takenAt"], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d)
                ? DateTime.SpecifyKind(d.Date, DateTimeKind.Utc)
                : DateTime.UtcNow.Date;

            var image = await ReadAllAsync(file);
            if (ProgressPhotoStore.DetectContentType(image) is null)
                return Results.BadRequest(new { error = "Formato no admitido (usa JPEG, PNG o WebP)." });

            byte[]? thumb = null;
            var thumbFile = form.Files["thumb"];
            if (thumbFile is { Length: > 0 } && thumbFile.Length <= ProgressPhotoStore.MaxThumbBytes)
            {
                thumb = await ReadAllAsync(thumbFile);
                if (ProgressPhotoStore.DetectContentType(thumb) is null) thumb = null;
            }

            var key = await store.SaveAsync(userId, image, thumb);
            var photo = new ProgressPhotoEntity
            {
                UserId = userId,
                TakenAt = takenAt,
                Pose = pose,
                FileKey = key,
                SizeBytes = image.LongLength + (thumb?.LongLength ?? 0),
                CreatedAt = DateTime.UtcNow,
            };
            db.ProgressPhotos.Add(photo);
            await db.SaveChangesAsync();
            return Results.Created($"/progress-photos/{photo.Id}", new { photo.Id, photo.TakenAt, photo.Pose, photo.SizeBytes });
        })
        .WithName("UploadProgressPhoto")
        .RequireAuthorization();

        app.MapGet("/progress-photos/{id:int}/image", (int id, bool? thumb, FitCycleDbContext db, ProgressPhotoStore store, ClaimsPrincipal user, HttpContext http) =>
        {
            var userId = CurrentUserId(user);
            var photo = db.ProgressPhotos.FirstOrDefault(p => p.Id == id && p.UserId == userId);
            if (photo is null) return Results.NotFound();
            var path = store.PathFor(userId, photo.FileKey, thumb == true);
            if (thumb == true && !File.Exists(path)) path = store.PathFor(userId, photo.FileKey, false); // no thumbnail uploaded
            if (!File.Exists(path)) return Results.NotFound();

            Span<byte> head = stackalloc byte[12];
            using (var fs = File.OpenRead(path)) { _ = fs.Read(head); }
            var contentType = ProgressPhotoStore.DetectContentType(head) ?? "application/octet-stream";
            // Private to this browser; never stored by shared caches.
            http.Response.Headers.CacheControl = "private, max-age=86400";
            return Results.File(path, contentType);
        })
        .WithName("GetProgressPhotoImage")
        .RequireAuthorization();

        app.MapDelete("/progress-photos/{id:int}", (int id, FitCycleDbContext db, ProgressPhotoStore store, ClaimsPrincipal user) =>
        {
            var userId = CurrentUserId(user);
            var photo = db.ProgressPhotos.FirstOrDefault(p => p.Id == id && p.UserId == userId);
            if (photo is null) return Results.NotFound();
            db.ProgressPhotos.Remove(photo);
            db.SaveChanges();
            store.Delete(userId, photo.FileKey);
            return Results.NoContent();
        })
        .WithName("DeleteProgressPhoto")
        .RequireAuthorization();

        return app;
    }

    private static int CurrentUserId(ClaimsPrincipal user) =>
        int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

    private static async Task<byte[]> ReadAllAsync(IFormFile file)
    {
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return ms.ToArray();
    }
}
