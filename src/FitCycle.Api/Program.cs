using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FitCycle.Api;
using FitCycle.Api.Endpoints;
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
// The key in appsettings.json is public (it's in the repo): anyone could mint a token for
// any user with it. Outside Development, if Jwt__SecretKey isn't set to something else,
// use a random key generated once and kept on the data volume next to the DB, so it
// survives restarts/redeploys. (Refresh tokens live in the DB, so even a new key only
// costs one silent refresh, never a logout.)
if (!builder.Environment.IsDevelopment() && JwtKeyStore.IsWeakOrPublic(jwtSettings.SecretKey))
{
    var dbFile = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)").Groups[1].Value;
    var keyDir = Path.GetDirectoryName(Path.GetFullPath(string.IsNullOrEmpty(dbFile) ? "fitcycle.db" : dbFile)) ?? ".";
    jwtSettings.SecretKey = JwtKeyStore.LoadOrCreate(keyDir);
    Console.WriteLine("[SECURITY] Jwt:SecretKey not configured — using the generated key stored on the data volume.");
}
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddScoped<IAuthService, AuthService>();

// Brute-force protection for sign-in / 2FA (failed attempts per account and per IP)
builder.Services.AddSingleton(new LoginAttemptLimiter
{
    MaxFailuresPerAccount = builder.Configuration.GetValue("Security:LoginMaxFailuresPerAccount", 5),
    MaxFailuresPerIp = builder.Configuration.GetValue("Security:LoginMaxFailuresPerIp", 20),
    Window = TimeSpan.FromMinutes(builder.Configuration.GetValue("Security:LoginLockoutMinutes", 15)),
});
// Plain request-rate cap for the anonymous auth endpoints that send email or create
// accounts (register, resend activation): stops spam/enumeration floods.
var authRequestsPerMinute = builder.Configuration.GetValue("Security:AuthRequestsPerMinute", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("auth-anon", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.ClientIp() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        {
            PermitLimit = authRequestsPerMinute,
            Window = TimeSpan.FromMinutes(1),
        }));
});

// Email
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(emailSettings);
builder.Services.AddScoped<IEmailService, EmailService>();

// Backups: daily local copy + daily off-site copy by email (see BackupScheduler)
builder.Services.AddScoped<DatabaseBackupService>();
// Progress photos: private folder on the data volume (NOT the public /uploads).
// ProgressPhotos:Root overrides it (tests use a temp dir).
var progressPhotosRoot = builder.Configuration["ProgressPhotos:Root"] is { Length: > 0 } photosCfg
    ? photosCfg
    : Path.Combine(!string.IsNullOrEmpty(dataDir) ? dataDir : builder.Environment.ContentRootPath, "progress-photos");
builder.Services.AddSingleton(new ProgressPhotoStore(progressPhotosRoot));
builder.Services.AddHostedService<FitCycle.Api.BackupScheduler>();

// Web Push (rest-over notice with the phone locked). VAPID keys live next to the DB so they
// survive redeploys — a new key would silently invalidate every device's subscription.
var pushKeyDir = Path.GetDirectoryName(Path.GetFullPath(
    System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)").Groups[1].Value is { Length: > 0 } pushDbFile ? pushDbFile : "fitcycle.db")) ?? ".";
builder.Services.AddSingleton(FitCycle.Api.Push.VapidKeys.LoadOrCreate(builder.Configuration, pushKeyDir));
builder.Services.AddHttpClient<FitCycle.Api.Push.IPushSender, FitCycle.Api.Push.WebPushSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<FitCycle.Api.Push.RestPushScheduler>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<FitCycle.Api.Push.RestPushScheduler>());
builder.Services.AddSingleton<FitCycle.Api.Push.WorkoutReminderService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<FitCycle.Api.Push.WorkoutReminderService>());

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
app.UseRateLimiter();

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
.AllowAnonymous();

app.MapGet("/version", () =>
{
    var v = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
    return Results.Ok(new { version = v });
})
.WithName("Version")
.AllowAnonymous();

// Endpoints live in Endpoints/*.cs, one module per area.
app.MapAuthEndpoints();
app.MapRoutineEndpoints(uploadsRoot);
app.MapWorkoutEndpoints();
app.MapWatchEndpoints();
app.MapMeasurementEndpoints();
app.MapAdminEndpoints(emailSettings);
app.MapAiEndpoints();
app.MapShareEndpoints();
app.MapDeloadEndpoints();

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
record SaveWorkoutRequest(DayOfWeek Day, DateTime StartedAt, DateTime CompletedAt, List<SaveWorkoutExerciseInput> Exercises, bool Deload = false);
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
