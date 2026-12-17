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
        .WithOpenApi()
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
        .WithOpenApi()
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
        .WithOpenApi()
        .RequireAuthorization();

        return app;
    }
}
