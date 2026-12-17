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

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// EF Core SQLite — support Railway volume mount via DATA_DIR env var
var dataDir = Environment.GetEnvironmentVariable("DATA_DIR");
if (!string.IsNullOrEmpty(dataDir) && !Directory.Exists(dataDir))
    Directory.CreateDirectory(dataDir);

// DATA_DIR takes priority over appsettings.json to ensure Railway volume is used
var connStr = !string.IsNullOrEmpty(dataDir)
    ? $"Data Source={Path.Combine(dataDir, "fitcycle.db")}"
    : (builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=fitcycle.db");
builder.Services.AddDbContext<FitCycleDbContext>(options =>
    options.UseSqlite(connStr));

builder.Services.AddScoped<IRoutineRepository, SqliteRoutineRepository>();
builder.Services.AddSingleton<WatchSessionStore>();

// JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddScoped<IAuthService, AuthService>();

// Email
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(emailSettings);
builder.Services.AddScoped<IEmailService, EmailService>();

// Backups: daily local copy + daily off-site copy by email (see BackupScheduler)
builder.Services.AddScoped<DatabaseBackupService>();
builder.Services.AddHostedService<FitCycle.Api.BackupScheduler>();

// AI providers (Groq primary, OpenRouter fallback, Gemini as last resort)
var groqSettings = builder.Configuration.GetSection("Groq").Get<GroqSettings>() ?? new GroqSettings();
var openRouterSettings = builder.Configuration.GetSection("OpenRouter").Get<OpenRouterSettings>() ?? new OpenRouterSettings();
var geminiSettings = builder.Configuration.GetSection("Gemini").Get<GeminiSettings>() ?? new GeminiSettings();
builder.Services.AddSingleton(groqSettings);
builder.Services.AddSingleton(openRouterSettings);
builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddSingleton<GroqAiService>();
builder.Services.AddSingleton<OpenRouterAiService>();
builder.Services.AddSingleton<GeminiService>();
// Order matters: Groq → OpenRouter → Gemini
builder.Services.AddSingleton<IAiService>(sp => new AiServiceWithFallback(
    new IAiService[]
    {
        sp.GetRequiredService<GroqAiService>(),
        sp.GetRequiredService<OpenRouterAiService>(),
        sp.GetRequiredService<GeminiService>(),
    },
    sp.GetRequiredService<ILogger<AiServiceWithFallback>>()));
builder.Services.AddScoped<IPdfImportService, PdfImportService>();
builder.Services.AddScoped<IExerciseImageAutoFiller, ExerciseImageAutoFiller>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.SecretKey))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOrAbove", policy =>
        policy.RequireRole("Admin", "Superuser", "SuperUserMaster"));
    options.AddPolicy("SuperuserOnly", policy =>
        policy.RequireRole("Superuser", "SuperUserMaster"));
    options.AddPolicy("SuperUserMasterOnly", policy =>
        policy.RequireRole("SuperUserMaster"));
});

var app = builder.Build();

// Apply migrations and seed data
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FitCycleDbContext>();

    // If DB already has tables but the InitialCreate migration isn't recorded,
    // mark only the InitialCreate as applied so Migrate() doesn't try to recreate tables.
    // Subsequent migrations (adding columns, etc.) must always run normally.
    try
    {
        var applied = db.Database.GetAppliedMigrations().ToList();
        if (applied.Count == 0)
        {
            // Check if tables already exist (DB was created outside of EF migrations)
            var tableExists = db.Database.ExecuteSqlRaw("SELECT 1 FROM Users LIMIT 1") >= 0;
            // Mark only the InitialCreate migration as applied
            var pending = db.Database.GetPendingMigrations().ToList();
            var initial = pending.FirstOrDefault(m => m.Contains("InitialCreate"));
            if (initial != null)
            {
                db.Database.ExecuteSqlRaw(
                    "INSERT OR IGNORE INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({0}, {1})",
                    initial, "8.0.11");
            }
        }
    }
    catch { /* Table may not exist yet — Migrate() will handle it */ }

    // Pre-migration backup: if there are pending migrations, backup the DB first
    try
    {
        var pendingMigrations = db.Database.GetPendingMigrations().ToList();
        if (pendingMigrations.Count > 0)
        {
            var pmConnStr = db.Database.GetConnectionString() ?? "";
            var pmMatch = System.Text.RegularExpressions.Regex.Match(pmConnStr, @"Data Source=(.+?)(?:;|$)");
            var pmDbPath = pmMatch.Success ? pmMatch.Groups[1].Value : "fitcycle.db";
            if (File.Exists(pmDbPath))
            {
                db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");
                var pmBackupDir = Path.Combine(Path.GetDirectoryName(pmDbPath) ?? ".", "backups");
                Directory.CreateDirectory(pmBackupDir);
                var pmBackupPath = Path.Combine(pmBackupDir, $"premigration_{DateTime.UtcNow:yyyyMMdd_HHmmss}.db");
                File.Copy(pmDbPath, pmBackupPath);
                Console.WriteLine($"[STARTUP] Pre-migration backup created: {pmBackupPath}");
                Console.WriteLine($"[STARTUP] Pending migrations: {string.Join(", ", pendingMigrations)}");
            }
        }
    }
    catch { /* Non-critical */ }

    try
    {
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[STARTUP] Migration failed: {ex.Message}");
        Console.Error.WriteLine($"[STARTUP] App will start but /health will report unhealthy if DB is broken.");
        // Don't throw — let the app start so Railway health check can detect failure and rollback
    }

    // Promote seeded admin (id=1) to SuperUserMaster if still Superuser
    var adminUser = db.Users.FirstOrDefault(u => u.Id == 1 && u.Role == UserRole.Superuser);
    if (adminUser != null)
    {
        adminUser.Role = UserRole.SuperUserMaster;
        db.SaveChanges();
    }

    // Update placeholder images to real ones for known exercises
    var repo = scope.ServiceProvider.GetRequiredService<IRoutineRepository>();
    if (repo is SqliteRoutineRepository sqliteRepo)
        sqliteRepo.UpdatePlaceholderImages();

    // Daily local backup on boot (the BackupScheduler also does it hourly + emails an off-site copy).
    try { scope.ServiceProvider.GetRequiredService<DatabaseBackupService>().EnsureDailyLocalBackup(); }
    catch { /* Non-critical: don't prevent app from starting */ }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.RoutePrefix = string.Empty);
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();

// Serve user-uploaded exercise images from the persistent volume.
// Falls back to wwwroot/uploads in local dev when DATA_DIR is not set.
var uploadsRoot = !string.IsNullOrEmpty(dataDir)
    ? Path.Combine(dataDir, "uploads")
    : Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "uploads");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads"
});

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", (FitCycleDbContext db) =>
{
    try
    {
        db.Database.ExecuteSqlRaw("SELECT 1");
        return Results.Ok(new
        {
            status = "Healthy",
            database = "Connected",
            utc = DateTime.UtcNow
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new
        {
            status = "Unhealthy",
            database = "Disconnected",
            error = ex.Message,
            utc = DateTime.UtcNow
        }, statusCode: 503);
    }
})
.WithName("Health")
.WithOpenApi()
.AllowAnonymous();

app.MapGet("/version", () =>
{
    var v = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
    return Results.Ok(new { version = v });
})
.WithName("Version")
.WithOpenApi()
.AllowAnonymous();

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
.WithOpenApi()
.AllowAnonymous();

app.MapPost("/auth/login", async (LoginRequest request, IAuthService auth) =>
{
    try
    {
        var result = await auth.LoginAsync(request);
        return Results.Ok(result);
    }
    catch (UnauthorizedAccessException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: 401);
    }
})
.WithName("Login")
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
.AllowAnonymous();

app.MapGet("/auth/me", async (ClaimsPrincipal user, IAuthService auth) =>
{
    var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (userIdClaim is null || !int.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    var info = await auth.GetUserInfoAsync(userId);
    return info is null ? Results.NotFound() : Results.Ok(info);
})
.WithName("GetCurrentUser")
.WithOpenApi()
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
.WithOpenApi()
.RequireAuthorization("SuperUserMasterOnly");

// -- Gestión de usuarios (SuperUserMaster only) --
app.MapGet("/users", async (IAuthService auth) =>
{
    var users = await auth.GetAllUsersAsync();
    return Results.Ok(users);
})
.WithName("GetUsers")
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
.RequireAuthorization("SuperUserMasterOnly");

app.MapDelete("/users/{id}", async (int id, ClaimsPrincipal user, IAuthService auth) =>
{
    var currentUserIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (currentUserIdClaim is null || !int.TryParse(currentUserIdClaim, out var currentUserId))
        return Results.Unauthorized();

    try
    {
        var deleted = await auth.DeleteUserAsync(id, currentUserId);
        return deleted ? Results.Ok(new { message = "Usuario eliminado." }) : Results.NotFound();
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("DeleteUser")
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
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

    await auth.ResetPasswordAsync(userId, request.NewPassword);
    return Results.Ok(new { message = "Contraseña actualizada." });
})
.WithName("ChangeMyPassword")
.WithOpenApi()
.RequireAuthorization();

// -- 2FA endpoints --
app.MapPost("/auth/verify-2fa", async (Verify2FARequest request, IAuthService auth) =>
{
    try
    {
        var result = await auth.Verify2FAAsync(request);
        return Results.Ok(result);
    }
    catch (UnauthorizedAccessException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: 401);
    }
})
.WithName("Verify2FA")
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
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
.WithOpenApi()
.RequireAuthorization();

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

// -- Apple Watch remote control (via iOS Shortcuts) --
// A PWA can't talk to the watch, but a Shortcut running ON the watch can hit a URL.
// The phone publishes its live workout (the exact list of steps its Next button walks)
// and polls; the watch sends next/prev/±kg commands authenticated with a personal token
// (Shortcuts can't refresh JWTs). Commands work even while the phone is locked: the
// server moves the cursor and the phone catches up as soon as it wakes.

static string HashWatchToken(string token) =>
    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

app.MapGet("/me/watch", (FitCycleDbContext db, ClaimsPrincipal user) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    var tok = db.WatchTokens.FirstOrDefault(w => w.UserId == userId);
    return Results.Ok(new { enabled = tok is not null, createdAt = tok?.CreatedAt, lastUsedAt = tok?.LastUsedAt });
})
.WithName("GetWatchStatus")
.WithOpenApi()
.RequireAuthorization();

// Creates (or replaces → revokes the old one) the user's watch token. The plain token
// is returned ONCE; only its hash is stored.
app.MapPost("/me/watch/token", (FitCycleDbContext db, ClaimsPrincipal user) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    var token = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');
    var existing = db.WatchTokens.FirstOrDefault(w => w.UserId == userId);
    if (existing is null)
    {
        existing = new WatchTokenEntity { UserId = userId };
        db.WatchTokens.Add(existing);
    }
    existing.TokenHash = HashWatchToken(token);
    existing.CreatedAt = DateTime.UtcNow;
    existing.LastUsedAt = null;
    db.SaveChanges();
    return Results.Ok(new { token, createdAt = existing.CreatedAt });
})
.WithName("CreateWatchToken")
.WithOpenApi()
.RequireAuthorization();

app.MapDelete("/me/watch/token", (FitCycleDbContext db, ClaimsPrincipal user, WatchSessionStore store) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    var existing = db.WatchTokens.FirstOrDefault(w => w.UserId == userId);
    if (existing is not null) { db.WatchTokens.Remove(existing); db.SaveChanges(); }
    store.End(userId);
    return Results.Ok(new { enabled = false });
})
.WithName("DeleteWatchToken")
.WithOpenApi()
.RequireAuthorization();

// Phone → server: publish the live workout. Accepted=false means the watch moved things
// the phone hasn't applied yet; the returned view tells the phone what to apply first.
app.MapPut("/watch/session", (WatchSessionPublish request, ClaimsPrincipal user, WatchSessionStore store) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    if (request.Steps is null || request.Steps.Count == 0)
        return Results.BadRequest(new { error = "steps are required" });
    var result = store.Publish(userId, request);
    return Results.Ok(new { accepted = result.Accepted, view = result.View });
})
.WithName("PublishWatchSession")
.WithOpenApi()
.RequireAuthorization();

app.MapGet("/watch/session", (ClaimsPrincipal user, WatchSessionStore store) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    return Results.Ok(new { view = store.Get(userId) });
})
.WithName("GetWatchSession")
.WithOpenApi()
.RequireAuthorization();

app.MapDelete("/watch/session", (ClaimsPrincipal user, WatchSessionStore store) =>
{
    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    store.End(userId);
    return Results.Ok(new { ended = true });
})
.WithName("EndWatchSession")
.WithOpenApi()
.RequireAuthorization();

// Watch → server. GET and POST both accepted so the Shortcut is a bare "Get contents of
// URL". Plain text by default (the Shortcut just shows it); ?format=json for structured.
app.MapMethods("/watch/cmd/{action}", new[] { "GET", "POST" },
    (string action, string? k, decimal? kg, string? lang, string? format, HttpRequest req,
     FitCycleDbContext db, WatchSessionStore store) =>
{
    var token = !string.IsNullOrWhiteSpace(k) ? k.Trim() : req.Headers["X-Watch-Token"].ToString().Trim();
    var asJson = string.Equals(format, "json", StringComparison.OrdinalIgnoreCase);
    var hash = string.IsNullOrEmpty(token) ? null : HashWatchToken(token);
    var tok = hash is null ? null : db.WatchTokens.FirstOrDefault(w => w.TokenHash == hash);
    if (tok is null)
    {
        const string msg = "Enlace del reloj no válido. Genera uno nuevo en FitCycle › Cuenta › Apple Watch.";
        return asJson
            ? Results.Json(new { ok = false, text = msg }, statusCode: 401)
            : Results.Text(msg, "text/plain; charset=utf-8", statusCode: 401);
    }
    // Throttled bookkeeping: one write per minute at most.
    if (tok.LastUsedAt is null || DateTime.UtcNow - tok.LastUsedAt > TimeSpan.FromMinutes(1))
    {
        tok.LastUsedAt = DateTime.UtcNow;
        db.SaveChanges();
    }
    var result = store.Command(tok.UserId, action, kg, lang);
    return asJson
        ? Results.Json(result)
        : Results.Text(result.Text, "text/plain; charset=utf-8");
})
.WithName("WatchCommand"); // no WithOpenApi(): it throws at startup on multi-verb endpoints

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

// -- Webhook de deploy (Railway llama aquí al terminar) --
app.MapPost("/webhook/deploy", async (HttpRequest req, IEmailService emailService, ILogger<Program> logger) =>
{
    // Validate webhook secret
    var secret = req.Headers["X-Webhook-Secret"].FirstOrDefault()
              ?? req.Query["secret"].FirstOrDefault();
    if (!string.IsNullOrEmpty(emailSettings.WebhookSecret) &&
        secret != emailSettings.WebhookSecret)
    {
        return Results.Unauthorized();
    }

    var status = req.Query["status"].FirstOrDefault() ?? "SUCCESS";
    var env = req.Query["env"].FirstOrDefault() ?? "production";

    try
    {
        await emailService.SendDeployNotificationAsync(status, env);
        logger.LogInformation("Deploy webhook processed: {Status} ({Env})", status, env);
        return Results.Ok(new { message = $"Notification sent: {status}" });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to send deploy notification");
        return Results.Ok(new { message = "Webhook received but email failed", error = ex.Message });
    }
})
.WithName("DeployWebhook")
.WithOpenApi()
.AllowAnonymous();

app.MapGet("/admin/download-db", (FitCycleDbContext db) =>
{
    var connStr = db.Database.GetConnectionString() ?? "";
    var match = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
    var dbPath = match.Success ? match.Groups[1].Value : "fitcycle.db";

    if (!File.Exists(dbPath))
        return Results.NotFound(new { error = $"BD no encontrada en: {dbPath} (conn: {connStr})" });

    // Flush WAL to main DB file so download includes all data
    db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");

    var bytes = File.ReadAllBytes(dbPath);
    return Results.File(bytes, "application/octet-stream", "fitcycle.db");
})
.WithName("DownloadDatabase")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

// -- Admin: SQL Query Console --
app.MapPost("/admin/query", (SqlQueryRequest req, FitCycleDbContext db) =>
{
    var sql = req.Query?.Trim() ?? "";
    if (string.IsNullOrEmpty(sql))
        return Results.BadRequest(new { error = "Query vacía." });

    // Only allow SELECT and PRAGMA
    var upper = sql.ToUpperInvariant();
    if (!upper.StartsWith("SELECT") && !upper.StartsWith("PRAGMA") && !upper.StartsWith("WITH"))
        return Results.BadRequest(new { error = "Solo se permiten consultas SELECT, PRAGMA o WITH." });

    // Block dangerous keywords even in subqueries
    var blocked = new[] { "DROP ", "DELETE ", "UPDATE ", "INSERT ", "ALTER ", "CREATE ", "ATTACH ", "DETACH " };
    if (blocked.Any(b => upper.Contains(b)))
        return Results.BadRequest(new { error = "Query contiene operaciones no permitidas." });

    try
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();

        var columns = Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetName(i)).ToList();
        var rows = new List<List<object?>>();
        var maxRows = 500;
        while (reader.Read() && rows.Count < maxRows)
        {
            var row = new List<object?>();
            for (int i = 0; i < reader.FieldCount; i++)
                row.Add(reader.IsDBNull(i) ? null : reader.GetValue(i));
            rows.Add(row);
        }

        return Results.Ok(new { columns, rows, rowCount = rows.Count, truncated = rows.Count >= maxRows });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
})
.WithName("AdminQuery")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

// -- Admin: Backups --
app.MapGet("/admin/backups", (FitCycleDbContext db) =>
{
    var connStr = db.Database.GetConnectionString() ?? "";
    var dbMatch = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
    var dbFilePath = dbMatch.Success ? dbMatch.Groups[1].Value : "fitcycle.db";
    var backupDir = Path.Combine(Path.GetDirectoryName(dbFilePath) ?? ".", "backups");

    if (!Directory.Exists(backupDir))
        return Results.Ok(new { backups = Array.Empty<object>() });

    var backups = Directory.GetFiles(backupDir, "fitcycle_*.db")
        .Select(f => new FileInfo(f))
        .OrderByDescending(f => f.Name)
        .Select(f => new { name = f.Name, size = f.Length, date = f.LastWriteTimeUtc })
        .ToList();

    return Results.Ok(new { backups });
})
.WithName("ListBackups")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

app.MapPost("/admin/backup", (FitCycleDbContext db) =>
{
    var connStr = db.Database.GetConnectionString() ?? "";
    var dbMatch = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
    var dbFilePath = dbMatch.Success ? dbMatch.Groups[1].Value : "fitcycle.db";

    if (!File.Exists(dbFilePath))
        return Results.NotFound(new { error = "BD no encontrada." });

    var backupDir = Path.Combine(Path.GetDirectoryName(dbFilePath) ?? ".", "backups");
    Directory.CreateDirectory(backupDir);

    db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");
    var backupName = $"fitcycle_{DateTime.UtcNow:yyyyMMdd}_{DateTime.UtcNow:HHmmss}.db";
    var backupPath = Path.Combine(backupDir, backupName);
    File.Copy(dbFilePath, backupPath);

    // Keep max 10 backups
    var allBackups = Directory.GetFiles(backupDir, "fitcycle_*.db").OrderBy(f => f).ToArray();
    if (allBackups.Length > 10)
    {
        foreach (var old in allBackups.Take(allBackups.Length - 10))
            File.Delete(old);
    }

    var info = new FileInfo(backupPath);
    return Results.Ok(new { success = true, name = backupName, size = info.Length, message = "Backup creado." });
})
.WithName("CreateBackup")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

app.MapPost("/admin/restore/{name}", (string name, FitCycleDbContext db) =>
{
    // Validate filename to prevent path traversal
    if (name.Contains("..") || name.Contains('/') || name.Contains('\\') || !name.EndsWith(".db"))
        return Results.BadRequest(new { error = "Nombre de backup inválido." });

    var connStr = db.Database.GetConnectionString() ?? "";
    var dbMatch = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
    var dbFilePath = dbMatch.Success ? dbMatch.Groups[1].Value : "fitcycle.db";
    var backupDir = Path.Combine(Path.GetDirectoryName(dbFilePath) ?? ".", "backups");
    var backupPath = Path.Combine(backupDir, name);

    if (!File.Exists(backupPath))
        return Results.NotFound(new { error = "Backup no encontrado." });

    try
    {
        // Create pre-restore backup
        db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");
        var preRestoreName = $"fitcycle_prerestore_{DateTime.UtcNow:yyyyMMdd}_{DateTime.UtcNow:HHmmss}.db";
        File.Copy(dbFilePath, Path.Combine(backupDir, preRestoreName));

        // Close EF connection before overwriting
        db.Database.CloseConnection();

        // Delete WAL/SHM files if present
        var walPath = dbFilePath + "-wal";
        var shmPath = dbFilePath + "-shm";
        if (File.Exists(walPath)) File.Delete(walPath);
        if (File.Exists(shmPath)) File.Delete(shmPath);

        // Overwrite DB with backup
        File.Copy(backupPath, dbFilePath, overwrite: true);

        return Results.Ok(new { success = true, message = $"BD restaurada desde {name}. Se creó backup previo: {preRestoreName}" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = $"Error al restaurar: {ex.Message}" });
    }
})
.WithName("RestoreBackup")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

app.MapGet("/admin/backup/download/{name}", (string name, FitCycleDbContext db) =>
{
    if (name.Contains("..") || name.Contains('/') || name.Contains('\\') || !name.EndsWith(".db"))
        return Results.BadRequest(new { error = "Nombre inválido." });

    var connStr = db.Database.GetConnectionString() ?? "";
    var dbMatch = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
    var dbFilePath = dbMatch.Success ? dbMatch.Groups[1].Value : "fitcycle.db";
    var backupDir = Path.Combine(Path.GetDirectoryName(dbFilePath) ?? ".", "backups");
    var backupPath = Path.Combine(backupDir, name);

    if (!File.Exists(backupPath))
        return Results.NotFound(new { error = "Backup no encontrado." });

    var bytes = File.ReadAllBytes(backupPath);
    return Results.File(bytes, "application/octet-stream", name);
})
.WithName("DownloadBackup")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

// Off-site backups (emailed daily by BackupScheduler): status + send now.
app.MapGet("/admin/backup/offsite", async (DatabaseBackupService backups, IEmailService email) =>
{
    var s = backups.ReadStatus();
    return Results.Ok(new
    {
        emailConfigured = email.IsConfigured,
        recipient = await backups.GetRecipientAsync(),
        lastSuccessAt = s.LastSuccessAt,
        lastAttemptAt = s.LastAttemptAt,
        lastError = s.LastError,
        lastSizeBytes = s.LastSizeBytes,
        attached = s.Attached,
    });
})
.WithName("OffsiteBackupStatus")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

app.MapPost("/admin/backup/offsite", async (DatabaseBackupService backups) =>
{
    var s = await backups.SendOffsiteAsync();
    var ok = s.LastSuccessAt == s.LastAttemptAt;
    return ok
        ? Results.Ok(new { success = true, recipient = s.Recipient, sizeBytes = s.LastSizeBytes, attached = s.Attached, message = s.LastError })
        : Results.Json(new { error = s.LastError ?? "Error al enviar la copia." }, statusCode: 502);
})
.WithName("SendOffsiteBackup")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly");

// Upload a .db / .db.gz (e.g. the emailed copy) so it can be restored on a fresh server.
app.MapPost("/admin/backup/upload", async (HttpRequest req, DatabaseBackupService backups) =>
{
    if (!req.HasFormContentType) return Results.BadRequest(new { error = "Falta el archivo." });
    var form = await req.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "El archivo está vacío." });
    var name = file.FileName ?? "";
    var gz = name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);
    if (!gz && !name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { error = "Sube un archivo .db o .db.gz." });
    try
    {
        await using var stream = file.OpenReadStream();
        var stored = backups.StoreUploadedBackup(stream, gz);
        return Results.Ok(new { success = true, name = stored, message = $"Copia subida como {stored}. Ya puedes restaurarla." });
    }
    catch (InvalidDataException ex) { return Results.BadRequest(new { error = ex.Message }); }
})
.WithName("UploadBackup")
.WithOpenApi()
.RequireAuthorization("SuperuserOnly")
.DisableAntiforgery();

// ====== AI Endpoints ======

app.MapPost("/ai/generate-routine", async (GenerateRoutineRequest request, IAiService ai, IRoutineRepository repo) =>
{
    if (!ai.IsConfigured)
        return Results.BadRequest(new { error = "No AI provider configured" });

    var muscleGroups = repo.GetAllMuscleGroups();
    var exercises = repo.GetExercises(null);
    var exerciseList = string.Join("\n", exercises.Select(e => $"- {e.Name} (id:{e.Id}, grupo:{e.MuscleGroup?.Name ?? "?"})"));
    var mgList = string.Join(", ", muscleGroups.Select(m => $"{m.Name} (id:{m.Id})"));

    var prompt = $@"Eres un entrenador personal experto. Genera una rutina semanal de gimnasio.

DATOS DEL USUARIO:
- Objetivo: {request.Goal}
- Nivel: {request.Level}
- Días disponibles: {request.Days}
- Equipamiento: {request.Equipment ?? "Gimnasio completo"}
- Notas adicionales: {request.Notes ?? "Ninguna"}

GRUPOS MUSCULARES DISPONIBLES:
{mgList}

EJERCICIOS DISPONIBLES (usa SOLO estos IDs y nombres):
{exerciseList}

Responde SOLO con JSON, sin markdown ni explicaciones.
Formato:
{{
  ""routines"": [
    {{
      ""dayOfWeek"": 1,
      ""muscleGroupIds"": [1, 3],
      ""exercises"": [
        {{
          ""exerciseId"": 5,
          ""sets"": 4,
          ""reps"": 12,
          ""weight"": 0,
          ""notes"": ""Consejo breve de forma"",
          ""supersetWith"": null
        }}
      ]
    }}
  ],
  ""explanation"": ""Explicación breve de por qué esta rutina es buena para el objetivo""
}}

Reglas:
- dayOfWeek: 1=Lunes, 2=Martes, 3=Miércoles, 4=Jueves, 5=Viernes, 6=Sábado
- Usa SOLO exerciseId de la lista proporcionada
- Distribuye músculos equilibradamente entre los días
- 4-6 ejercicios por día, 3-4 series por ejercicio
- Weight en 0 (el usuario lo ajustará)
- Incluye superseries cuando tenga sentido (supersetWith = nombre exacto del ejercicio pareja)";

    var (text, error) = await ai.GenerateContentAsync(prompt, maxOutputTokens: 8192);
    if (error != null) return Results.BadRequest(new { error });

    return Results.Ok(new { routine = System.Text.Json.JsonSerializer.Deserialize<object>(text!) });
})
.WithName("AIGenerateRoutine")
.WithOpenApi()
.RequireAuthorization();

app.MapGet("/ai/workout-analysis", async (FitCycleDbContext db, ClaimsPrincipal user, IAiService ai) =>
{
    if (!ai.IsConfigured)
        return Results.BadRequest(new { error = "No AI provider configured" });

    var userId = int.Parse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
    var weeksAgo = DateTime.UtcNow.AddDays(-56); // 8 weeks
    var sessions = db.WorkoutSessions
        .Where(w => w.UserId == userId && w.CompletedAt >= weeksAgo)
        .Include(s => s.ExerciseLogs)
        .OrderBy(s => s.CompletedAt)
        .ToList();

    if (sessions.Count < 3)
        return Results.Ok(new { analysis = "Necesitas al menos 3 entrenamientos para generar un análisis." });

    var workoutSummary = sessions.Select(s => new
    {
        date = s.CompletedAt.ToString("yyyy-MM-dd"),
        day = s.Day.ToString(),
        duration = (s.CompletedAt - s.StartedAt).TotalMinutes,
        exercises = s.ExerciseLogs.Select(e => new
        {
            name = e.ExerciseName,
            muscle = e.MuscleGroupName,
            sets = e.Sets,
            reps = e.Reps,
            weight = e.Weight
        })
    });

    var jsonData = System.Text.Json.JsonSerializer.Serialize(workoutSummary);

    var prompt = $@"Eres un entrenador personal experto analizando el progreso de un atleta.

HISTORIAL DE ENTRENAMIENTOS (últimas 8 semanas):
{jsonData}

Analiza y responde en JSON:
{{
  ""summary"": ""Resumen general del progreso en 2-3 frases"",
  ""strengths"": [""Punto fuerte 1"", ""Punto fuerte 2""],
  ""improvements"": [""Área de mejora 1"", ""Área de mejora 2""],
  ""plateaus"": [""Ejercicio estancado 1 con explicación""],
  ""recommendations"": [""Recomendación específica 1"", ""Recomendación 2"", ""Recomendación 3""],
  ""weeklyConsistency"": ""Evaluación de consistencia semanal"",
  ""muscleBalance"": ""Evaluación del balance muscular""
}}

Sé específico con nombres de ejercicios y pesos. Responde SOLO con JSON.";

    var (text, error) = await ai.GenerateContentAsync(prompt, maxOutputTokens: 4096);
    if (error != null) return Results.BadRequest(new { error });

    return Results.Ok(new { analysis = System.Text.Json.JsonSerializer.Deserialize<object>(text!) });
})
.WithName("AIWorkoutAnalysis")
.WithOpenApi()
.RequireAuthorization();

app.MapPost("/ai/exercise-suggestions", async (ExerciseSuggestionRequest request, IAiService ai, IRoutineRepository repo) =>
{
    if (!ai.IsConfigured)
        return Results.BadRequest(new { error = "No AI provider configured" });

    var exercises = repo.GetExercises(null);
    var exerciseList = string.Join("\n", exercises.Select(e => $"- {e.Name} (grupo: {e.MuscleGroup?.Name ?? "?"})"));

    var prompt = $@"Eres un entrenador personal. El usuario pregunta: ""{request.Query}""

EJERCICIOS DISPONIBLES EN LA APP:
{exerciseList}

Responde en JSON:
{{
  ""suggestions"": [
    {{ ""name"": ""Nombre exacto del ejercicio"", ""reason"": ""Por qué es buena opción"" }}
  ],
  ""tips"": ""Consejo adicional relevante a la consulta""
}}

Reglas:
- Usa SOLO ejercicios de la lista proporcionada (nombres exactos)
- Máximo 5 sugerencias
- Si preguntan por alternativas, busca ejercicios del mismo grupo muscular
- Responde SOLO con JSON";

    var (text, error) = await ai.GenerateContentAsync(prompt);
    if (error != null) return Results.BadRequest(new { error });

    return Results.Ok(new { result = System.Text.Json.JsonSerializer.Deserialize<object>(text!) });
})
.WithName("AIExerciseSuggestions")
.WithOpenApi()
.RequireAuthorization();

// -- Form notes for an exercise (AI-generated, cached in DB) --
app.MapGet("/ai/exercise-form/{id:int}", async (int id, FitCycleDbContext db, IAiService ai) =>
{
    var ex = db.Exercises.Include(e => e.MuscleGroup).FirstOrDefault(e => e.Id == id);
    if (ex == null) return Results.NotFound();

    // Return cached if we have it
    if (!string.IsNullOrWhiteSpace(ex.FormNotes))
        return Results.Ok(new { cached = true, notes = ex.FormNotes });

    if (!ai.IsConfigured)
        return Results.BadRequest(new { error = "No AI provider configured" });

    var prompt = $@"Eres un entrenador personal experto. Genera consejos de técnica para el ejercicio: {ex.Name} (grupo: {ex.MuscleGroup?.Name ?? "?"}).

Responde SOLO con JSON, sin markdown ni texto adicional. Formato:
{{
  ""technique"": [""Consejo de técnica 1"", ""Consejo 2"", ""Consejo 3""],
  ""commonError"": ""Error más común que cometen los principiantes"",
  ""breathing"": ""Patrón de respiración recomendado""
}}

Sé conciso (cada consejo máximo 15 palabras). En español.";

    var (text, error) = await ai.GenerateContentAsync(prompt, maxOutputTokens: 1024);
    if (error != null || string.IsNullOrWhiteSpace(text)) return Results.BadRequest(new { error });

    ex.FormNotes = text.Trim();
    db.SaveChanges();
    return Results.Ok(new { cached = false, notes = ex.FormNotes });
})
.WithName("AIExerciseForm")
.WithOpenApi()
.RequireAuthorization();

app.MapFallbackToFile("index.html");

app.Run();

record GenerateRoutineRequest(string Goal, string Level, int Days, string? Equipment = null, string? Notes = null);
record ExerciseSuggestionRequest(string Query);
record SetVideoRequest(string? VideoUrl);
record UpdateProfileRequest(string? Username = null, string? Email = null);
record ChangeMyPasswordRequest(string CurrentPassword, string NewPassword);
record SqlQueryRequest(string Query);
record CreateExerciseRequest(string Name, int MuscleGroupId);
record ExerciseInput(int ExerciseId, int Sets, int Reps);
record UpdateDayRoutineRequest(List<int> MuscleGroupIds, List<RoutineExerciseInput>? Exercises,
    string? CardioType = "", int CardioMinutes = 0, string? AbsExercise = "", int AbsSets = 0, int AbsReps = 0);
record SaveWorkoutExerciseInput(int ExerciseId, string ExerciseName, int Sets, int Reps, decimal Weight, string MuscleGroupName, string SetDetails = "");
record SaveWorkoutRequest(DayOfWeek Day, DateTime StartedAt, DateTime CompletedAt, List<SaveWorkoutExerciseInput> Exercises);
record SaveExerciseNoteRequest(string ExerciseName, string Note);
record CopyRoutinesRequest(int SourceUserId, int TargetUserId);
record SaveTemplateRequest(string Name, string? Description, int SourceUserId);
record ApplyTemplateRequest(int TargetUserId);
record SaveMeasurementRequest(
    DateTime? MeasuredAt = null,
    decimal? Weight = null, decimal? Height = null,
    decimal? Chest = null, decimal? Waist = null, decimal? Hips = null,
    decimal? BicepLeft = null, decimal? BicepRight = null,
    decimal? ThighLeft = null, decimal? ThighRight = null,
    decimal? CalfLeft = null, decimal? CalfRight = null,
    decimal? Neck = null, decimal? BodyFat = null, string? Notes = null);

// Exposes the Program entry point to WebApplicationFactory<Program> in the
// integration test project (tests/FitCycle.Api.Tests).
public partial class Program { }
