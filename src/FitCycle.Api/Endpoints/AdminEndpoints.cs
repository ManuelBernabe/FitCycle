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

/// <summary>Deploy webhook, DB download, SQL console and backups (local + off-site).</summary>
public static class AdminEndpoints
{
    public static WebApplication MapAdminEndpoints(this WebApplication app, EmailSettings emailSettings)
    {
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
        .RequireAuthorization("SuperuserOnly");

        // Off-site backups (emailed every Backup:OffsiteEveryDays by BackupScheduler): status + send now.
        app.MapGet("/admin/backup/offsite", async (DatabaseBackupService backups, IEmailService email, IConfiguration config) =>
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
                intervalDays = BackupScheduler.OffsiteEveryDays(config),
            });
        })
        .WithName("OffsiteBackupStatus")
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
        .RequireAuthorization("SuperuserOnly");

        // Upload a .db / .db.gz / .zip (e.g. the emailed copy) so it can be restored on a fresh server.
        app.MapPost("/admin/backup/upload", async (HttpRequest req, DatabaseBackupService backups) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest(new { error = "Falta el archivo." });
            var form = await req.ReadFormAsync();
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "El archivo está vacío." });
            var name = file.FileName ?? "";
            DatabaseBackupService.UploadKind kind;
            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) kind = DatabaseBackupService.UploadKind.Zip;
            else if (name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) kind = DatabaseBackupService.UploadKind.Gzip;
            else if (name.EndsWith(".db", StringComparison.OrdinalIgnoreCase)) kind = DatabaseBackupService.UploadKind.Db;
            else return Results.BadRequest(new { error = "Sube un archivo .zip, .db o .db.gz." });
            try
            {
                await using var stream = file.OpenReadStream();
                var stored = backups.StoreUploadedBackup(stream, kind);
                return Results.Ok(new { success = true, name = stored, message = $"Copia subida como {stored}. Ya puedes restaurarla." });
            }
            catch (InvalidDataException ex) { return Results.BadRequest(new { error = ex.Message }); }
        })
        .WithName("UploadBackup")
        .RequireAuthorization("SuperuserOnly")
        .DisableAntiforgery();

        return app;
    }
}
