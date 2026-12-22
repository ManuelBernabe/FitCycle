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

/// <summary>Sign-in, sessions, 2FA, user management and self-service profile.</summary>
public static class AuthEndpoints
{
    public static WebApplication MapAuthEndpoints(this WebApplication app)
    {
        // -- Autenticación --
        app.MapPost("/auth/register", async (RegisterRequest request, IAuthService auth, IEmailService emailService, EmailSettings emailCfg, ILogger<Program> logger) =>
        {
            try
            {
                var result = await auth.RegisterAsync(request);

                // Fire-and-forget activation email
                var activationUrl = $"{emailCfg.AppBaseUrl}/auth/activate?token={result.ActivationToken}";
                _ = Task.Run(async () =>
                {
                    try { await emailService.SendActivationEmailAsync(request.Email, request.Username, activationUrl); }
                    catch (Exception ex) { logger.LogError(ex, "Failed to send activation email to {Email}", request.Email); }
                });

                return Results.Ok(new { message = result.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("Register")
        .RequireRateLimiting("auth-anon")
        .AllowAnonymous();

        app.MapPost("/auth/login", async (LoginRequest request, IAuthService auth, LoginAttemptLimiter limiter, HttpContext ctx) =>
        {
            var ip = ctx.ClientIp();
            if (limiter.GetLockout(request.Username, ip) is { } wait)
                return ctx.TooManyAttempts(wait);
            try
            {
                var result = await auth.LoginAsync(request);
                limiter.RecordSuccess(request.Username);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                // Only wrong credentials count — "account not activated" is not a guess.
                if (ex.Message.StartsWith("Credenciales", StringComparison.OrdinalIgnoreCase))
                    limiter.RecordFailure(request.Username, ip);
                return Results.Json(new { error = ex.Message }, statusCode: 401);
            }
        })
        .WithName("Login")
        .AllowAnonymous();

        app.MapGet("/auth/activate", async (string token, IAuthService auth) =>
        {
            var success = await auth.ActivateAsync(token);
            var html = success
                ? @"<!DOCTYPE html><html><head><meta charset=""UTF-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1.0""><title>Cuenta Activada</title></head>
        <body style=""margin:0;padding:0;background:#f3f0fc;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;display:flex;align-items:center;justify-content:center;min-height:100vh;"">
        <div style=""background:#fff;border-radius:16px;padding:40px;text-align:center;max-width:400px;box-shadow:0 4px 24px rgba(0,0,0,0.1);"">
        <div style=""font-size:48px;font-weight:bold;color:#512BD4;letter-spacing:2px;margin-bottom:8px;"">FC</div>
        <div style=""font-size:48px;margin:16px 0;"">&#10003;</div>
        <h1 style=""color:#28a745;font-size:24px;margin:0 0 12px;"">Cuenta activada</h1>
        <p style=""color:#555;font-size:16px;line-height:1.6;"">Tu cuenta ha sido activada correctamente. Ya puedes iniciar sesión.</p>
        <a href=""/"" style=""display:inline-block;margin-top:20px;background:#512BD4;color:#fff;padding:12px 32px;border-radius:8px;text-decoration:none;font-weight:600;"">Ir a FitCycle</a>
        </div></body></html>"
                : @"<!DOCTYPE html><html><head><meta charset=""UTF-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1.0""><title>Error de Activación</title></head>
        <body style=""margin:0;padding:0;background:#f3f0fc;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;display:flex;align-items:center;justify-content:center;min-height:100vh;"">
        <div style=""background:#fff;border-radius:16px;padding:40px;text-align:center;max-width:400px;box-shadow:0 4px 24px rgba(0,0,0,0.1);"">
        <div style=""font-size:48px;font-weight:bold;color:#512BD4;letter-spacing:2px;margin-bottom:8px;"">FC</div>
        <div style=""font-size:48px;margin:16px 0;"">&#10007;</div>
        <h1 style=""color:#dc3545;font-size:24px;margin:0 0 12px;"">Enlace inválido o expirado</h1>
        <p style=""color:#555;font-size:16px;line-height:1.6;"">El enlace de activación no es válido o ha expirado. Solicita uno nuevo desde la pantalla de login.</p>
        <a href=""/"" style=""display:inline-block;margin-top:20px;background:#512BD4;color:#fff;padding:12px 32px;border-radius:8px;text-decoration:none;font-weight:600;"">Ir a FitCycle</a>
        </div></body></html>";
            return Results.Content(html, "text/html");
        })
        .WithName("ActivateAccount")
        .AllowAnonymous();

        app.MapPost("/auth/resend-activation", async (ResendActivationRequest request, IAuthService auth, IEmailService emailService, EmailSettings emailCfg, ILogger<Program> logger) =>
        {
            var token = await auth.ResendActivationAsync(request.Email);
            if (token != null)
            {
                var activationUrl = $"{emailCfg.AppBaseUrl}/auth/activate?token={token}";
                _ = Task.Run(async () =>
                {
                    try { await emailService.SendActivationEmailAsync(request.Email, "", activationUrl); }
                    catch (Exception ex) { logger.LogError(ex, "Failed to resend activation email to {Email}", request.Email); }
                });
            }
            // Always return OK to prevent email enumeration
            return Results.Ok(new { message = "Si el email está registrado, recibirás un enlace de activación." });
        })
        .WithName("ResendActivation")
        .RequireRateLimiting("auth-anon")
        .AllowAnonymous();

        app.MapPost("/auth/refresh", async (RefreshRequest request, IAuthService auth) =>
        {
            try
            {
                var result = await auth.RefreshTokenAsync(request);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Json(new { error = "Refresh token inválido o expirado." }, statusCode: 401);
            }
        })
        .WithName("RefreshToken")
        .AllowAnonymous();

        // Logout: revoke this device's refresh token server-side (possession of the token is the
        // proof, so it works even with an expired access token). Always 204.
        app.MapPost("/auth/logout", async (RefreshRequest request, IAuthService auth) =>
        {
            await auth.RevokeRefreshTokenAsync(request.RefreshToken);
            return Results.NoContent();
        })
        .WithName("Logout")
        .AllowAnonymous();

        // "Close every session": revokes all devices of the signed-in user.
        app.MapPost("/me/logout-all", async (ClaimsPrincipal user, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();
            await auth.RevokeAllSessionsAsync(userId);
            return Results.NoContent();
        })
        .WithName("LogoutAll")
        .RequireAuthorization();

        app.MapGet("/auth/me", async (ClaimsPrincipal user, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var info = await auth.GetUserInfoAsync(userId);
            return info is null ? Results.NotFound() : Results.Ok(info);
        })
        .WithName("GetCurrentUser")
        .RequireAuthorization();

        // -- Impersonar usuario (solo Superuser) --
        app.MapPost("/auth/impersonate/{userId}", async (int userId, IAuthService auth) =>
        {
            try
            {
                var result = await auth.ImpersonateAsync(userId);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("ImpersonateUser")
        .RequireAuthorization("SuperUserMasterOnly");

        // -- Gestión de usuarios (SuperUserMaster only) --
        app.MapGet("/users", async (IAuthService auth) =>
        {
            var users = await auth.GetAllUsersAsync();
            return Results.Ok(users);
        })
        .WithName("GetUsers")
        .RequireAuthorization("AdminOrAbove");

        app.MapPost("/users", async (CreateUserRequest request, IAuthService auth) =>
        {
            try
            {
                var user = await auth.CreateUserAsync(request);
                return Results.Created($"/users/{user.Id}", user);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("CreateUser")
        .RequireAuthorization("SuperUserMasterOnly");

        app.MapPut("/users/{id}", async (int id, UpdateUserRequest request, IAuthService auth) =>
        {
            try
            {
                var user = await auth.UpdateUserAsync(id, request);
                return Results.Ok(user);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("UpdateUser")
        .RequireAuthorization("SuperUserMasterOnly");

        app.MapDelete("/users/{id}", async (int id, ClaimsPrincipal user, IAuthService auth, FitCycleDbContext db, ProgressPhotoStore photos) =>
        {
            var currentUserIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (currentUserIdClaim is null || !int.TryParse(currentUserIdClaim, out var currentUserId))
                return Results.Unauthorized();

            try
            {
                var deleted = await auth.DeleteUserAsync(id, currentUserId);
                if (!deleted) return Results.NotFound();
                // Progress photos are private body pictures: remove rows and files with the user.
                db.ProgressPhotos.RemoveRange(db.ProgressPhotos.Where(p => p.UserId == id));
                db.PushSubscriptions.RemoveRange(db.PushSubscriptions.Where(s => s.UserId == id));
                db.Goals.RemoveRange(db.Goals.Where(g => g.UserId == id));
                db.WorkoutReminders.RemoveRange(db.WorkoutReminders.Where(r => r.UserId == id));
                db.SharedRoutines.RemoveRange(db.SharedRoutines.Where(r => r.UserId == id));
                db.DeloadWeeks.RemoveRange(db.DeloadWeeks.Where(r => r.UserId == id));
                await db.SaveChangesAsync();
                photos.DeleteAllForUser(id);
                return Results.Ok(new { message = "Usuario eliminado." });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("DeleteUser")
        .RequireAuthorization("SuperUserMasterOnly");

        app.MapPut("/users/{id}/password", async (int id, ResetPasswordRequest request, IAuthService auth) =>
        {
            try
            {
                await auth.ResetPasswordAsync(id, request.NewPassword);
                return Results.Ok(new { message = "Contraseña actualizada." });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("ResetPassword")
        .RequireAuthorization("SuperUserMasterOnly");

        // -- Self-service profile endpoints (any authenticated user) --
        app.MapPut("/me/profile", async (UpdateProfileRequest request, ClaimsPrincipal user, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            try
            {
                var updated = await auth.UpdateUserAsync(userId, new UpdateUserRequest(request.Username, request.Email, null, null));
                return Results.Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("UpdateMyProfile")
        .RequireAuthorization();

        app.MapPut("/me/password", async (ChangeMyPasswordRequest request, ClaimsPrincipal user, IAuthService auth, FitCycleDbContext db) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var dbUser = await db.Users.FindAsync(userId);
            if (dbUser is null) return Results.NotFound();

            if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, dbUser.PasswordHash))
                return Results.BadRequest(new { error = "Contraseña actual incorrecta." });

            try
            {
                await auth.ResetPasswordAsync(userId, request.NewPassword); // revokes every session...
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            var session = await auth.IssueTokensAsync(userId);          // ...except a fresh one for this device
            return Results.Ok(new { message = "Contraseña actualizada.", session.AccessToken, session.RefreshToken, session.User });
        })
        .WithName("ChangeMyPassword")
        .RequireAuthorization();

        // -- 2FA endpoints --
        app.MapPost("/auth/verify-2fa", async (Verify2FARequest request, IAuthService auth, LoginAttemptLimiter limiter, HttpContext ctx) =>
        {
            // Keyed by the temp token: 5 wrong codes burn it (a new one needs the password again).
            var key = "2fa:" + request.TempToken;
            var ip = ctx.ClientIp();
            if (limiter.GetLockout(key, ip) is { } wait)
                return ctx.TooManyAttempts(wait);
            try
            {
                var result = await auth.Verify2FAAsync(request);
                limiter.RecordSuccess(key);
                return Results.Ok(result);
            }
            catch (UnauthorizedAccessException ex)
            {
                limiter.RecordFailure(key, ip);
                return Results.Json(new { error = ex.Message }, statusCode: 401);
            }
        })
        .WithName("Verify2FA")
        .AllowAnonymous();

        app.MapGet("/me/2fa/status", async (ClaimsPrincipal user, FitCycleDbContext db) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var dbUser = await db.Users.FindAsync(userId);
            if (dbUser is null) return Results.NotFound();

            return Results.Ok(new TwoFactorStatusResponse(dbUser.TwoFactorEnabled));
        })
        .WithName("Get2FAStatus")
        .RequireAuthorization();

        app.MapPost("/me/2fa/setup", async (ClaimsPrincipal user, FitCycleDbContext db, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var dbUser = await db.Users.FindAsync(userId);
            if (dbUser is null) return Results.NotFound();

            if (dbUser.TwoFactorEnabled)
                return Results.BadRequest(new { error = "2FA ya está activado." });

            var result = auth.Setup2FA(dbUser);
            return Results.Ok(result);
        })
        .WithName("Setup2FA")
        .RequireAuthorization();

        app.MapPost("/me/2fa/confirm", async (Confirm2FARequest request, ClaimsPrincipal user, FitCycleDbContext db, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var dbUser = await db.Users.FindAsync(userId);
            if (dbUser is null) return Results.NotFound();

            try
            {
                var result = auth.Confirm2FA(dbUser, request.Code);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("Confirm2FA")
        .RequireAuthorization();

        app.MapPost("/me/2fa/disable", async (Disable2FARequest request, ClaimsPrincipal user, FitCycleDbContext db, IAuthService auth) =>
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
                return Results.Unauthorized();

            var dbUser = await db.Users.FindAsync(userId);
            if (dbUser is null) return Results.NotFound();

            try
            {
                auth.Disable2FA(dbUser, request.Password);
                return Results.Ok(new { message = "2FA desactivado." });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithName("Disable2FA")
        .RequireAuthorization();

        return app;
    }
}
