using System.IO.Compression;
using System.Text.Json;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FitCycle.Infrastructure.Services;

/// <summary>
/// Database backups. Local copies live in "backups/" next to the DB (same Railway volume),
/// which does not survive losing that volume — so a compressed snapshot is also emailed
/// off-site every day, and an uploaded snapshot can be put back on a fresh server.
/// </summary>
public class DatabaseBackupService
{
    /// <summary>Zipped snapshots above this go out as a notice instead of an attachment
    /// (Brevo caps the whole message at 10 MB, base64 adds ~33%).</summary>
    public const long MaxAttachmentBytes = 7 * 1024 * 1024;
    private const int MaxLocalBackups = 10;
    private const string StatusFileName = "offsite_status.json";

    private readonly FitCycleDbContext _db;
    private readonly IEmailService _email;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<DatabaseBackupService> _logger;

    public DatabaseBackupService(FitCycleDbContext db, IEmailService email, EmailSettings emailSettings,
        ILogger<DatabaseBackupService> logger)
    {
        _db = db;
        _email = email;
        _emailSettings = emailSettings;
        _logger = logger;
    }

    public string DbFilePath
    {
        get
        {
            var connStr = _db.Database.GetConnectionString() ?? "";
            var m = System.Text.RegularExpressions.Regex.Match(connStr, @"Data Source=(.+?)(?:;|$)");
            return m.Success ? m.Groups[1].Value : "fitcycle.db";
        }
    }

    public string BackupDir => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbFilePath)) ?? ".", "backups");

    /// <summary>
    /// Consistent copy of the live DB via SQLite's VACUUM INTO (safe while the app is
    /// writing, unlike a raw File.Copy next to an active WAL).
    /// </summary>
    public string CreateSnapshot(string fileName)
    {
        Directory.CreateDirectory(BackupDir);
        var target = Path.Combine(BackupDir, fileName);
        if (File.Exists(target)) File.Delete(target);
        using (var conn = new SqliteConnection($"Data Source={DbFilePath}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "VACUUM INTO $path;";
            cmd.Parameters.AddWithValue("$path", target);
            cmd.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();
        return target;
    }

    /// <summary>Daily local copy (fitcycle_yyyyMMdd_HHmmss.db) if none exists yet today; keeps the last 10.</summary>
    public string? EnsureDailyLocalBackup()
    {
        if (!File.Exists(DbFilePath)) return null;
        Directory.CreateDirectory(BackupDir);
        var today = DateTime.UtcNow.ToString("yyyyMMdd");
        var existing = Directory.GetFiles(BackupDir, $"fitcycle_{today}*.db").OrderBy(f => f).LastOrDefault();
        if (existing is not null) return existing;
        var path = CreateSnapshot($"fitcycle_{today}_{DateTime.UtcNow:HHmmss}.db");
        PruneLocalBackups();
        return path;
    }

    public void PruneLocalBackups()
    {
        var all = Directory.GetFiles(BackupDir, "fitcycle_*.db").OrderBy(f => f).ToArray();
        foreach (var old in all.Take(Math.Max(0, all.Length - MaxLocalBackups)))
            File.Delete(old);
    }

    /// <summary>Who receives off-site backups: Email:NotifyEmail, else the SMTP user, else the master account.</summary>
    public async Task<string?> GetRecipientAsync()
    {
        if (!string.IsNullOrWhiteSpace(_emailSettings.NotifyEmail)) return _emailSettings.NotifyEmail;
        if (!string.IsNullOrWhiteSpace(_emailSettings.SmtpUser) && _emailSettings.SmtpUser.Contains('@')) return _emailSettings.SmtpUser;
        return await _db.Users
            .Where(u => u.Role == UserRole.SuperUserMaster && u.Email != "")
            .Select(u => u.Email)
            .FirstOrDefaultAsync();
    }

    /// <summary>Entry name of the DB inside the emailed .zip.</summary>
    public const string ZipEntryName = "fitcycle.db";

    /// <summary>
    /// .zip (not .gz): Brevo only accepts a fixed list of attachment extensions and .gz is
    /// not on it — the first real off-site send was rejected for that. .zip is accepted by
    /// every provider and opens natively on iPhone/Windows/Mac.
    /// </summary>
    public static byte[] Zip(string path)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry(ZipEntryName, CompressionLevel.SmallestSize);
            using var dst = entry.Open();
            using var src = File.OpenRead(path);
            src.CopyTo(dst);
        }
        return output.ToArray();
    }

    /// <summary>Upload format, from the file extension.</summary>
    public enum UploadKind { Db, Gzip, Zip }

    /// <summary>Accepts a .db, .db.gz or .zip upload, validates it is a SQLite file and stores it as a restorable backup.</summary>
    public string StoreUploadedBackup(Stream upload, UploadKind kind)
    {
        Directory.CreateDirectory(BackupDir);
        var name = $"fitcycle_uploaded_{DateTime.UtcNow:yyyyMMdd_HHmmss}.db";
        var path = Path.Combine(BackupDir, name);
        using (var file = File.Create(path))
        {
            switch (kind)
            {
                case UploadKind.Gzip:
                    using (var gz = new GZipStream(upload, CompressionMode.Decompress)) gz.CopyTo(file);
                    break;
                case UploadKind.Zip:
                    using (var zip = new ZipArchive(upload, ZipArchiveMode.Read))
                    {
                        var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
                                    ?? zip.Entries.FirstOrDefault(e => e.Length > 0);
                        if (entry is null) throw new InvalidDataException("El .zip no contiene ninguna base de datos.");
                        using var src = entry.Open();
                        src.CopyTo(file);
                    }
                    break;
                default:
                    upload.CopyTo(file);
                    break;
            }
        }

        var header = new byte[16];
        using (var check = File.OpenRead(path))
        {
            var read = check.Read(header, 0, header.Length);
            if (read < 16 || System.Text.Encoding.ASCII.GetString(header, 0, 15) != "SQLite format 3")
            {
                check.Dispose();
                File.Delete(path);
                throw new InvalidDataException("El archivo no es una base de datos SQLite válida.");
            }
        }
        return name;
    }

    public record OffsiteStatus(DateTime? LastSuccessAt, DateTime? LastAttemptAt, string? LastError,
        string? Recipient, long? LastSizeBytes, bool Attached);

    public OffsiteStatus ReadStatus()
    {
        try
        {
            var path = Path.Combine(BackupDir, StatusFileName);
            if (File.Exists(path))
                return JsonSerializer.Deserialize<OffsiteStatus>(File.ReadAllText(path)) ?? Empty;
        }
        catch { /* corrupt status → treat as never sent */ }
        return Empty;
    }

    private static readonly OffsiteStatus Empty = new(null, null, null, null, null, false);

    private void WriteStatus(OffsiteStatus status)
    {
        Directory.CreateDirectory(BackupDir);
        File.WriteAllText(Path.Combine(BackupDir, StatusFileName), JsonSerializer.Serialize(status));
    }

    /// <summary>True when the last successful off-site copy is older than <paramref name="maxAge"/>.</summary>
    public bool OffsiteDue(TimeSpan maxAge)
    {
        var s = ReadStatus();
        // Don't hammer the mail provider after a failure: retry at most every 3 h.
        if (s.LastAttemptAt is { } attempt && s.LastSuccessAt != attempt && DateTime.UtcNow - attempt < TimeSpan.FromHours(3))
            return false;
        return s.LastSuccessAt is null || DateTime.UtcNow - s.LastSuccessAt.Value >= maxAge;
    }

    /// <summary>Snapshots, compresses and emails the DB. Never throws: the outcome goes to the status file.</summary>
    public async Task<OffsiteStatus> SendOffsiteAsync()
    {
        var now = DateTime.UtcNow;
        string? recipient = null;
        try
        {
            if (!_email.IsConfigured)
                throw new InvalidOperationException("El email no está configurado (Brevo, Resend o SMTP).");
            recipient = await GetRecipientAsync();
            if (string.IsNullOrWhiteSpace(recipient))
                throw new InvalidOperationException("No hay destinatario: configura Email__NotifyEmail.");

            var snapshot = CreateSnapshot($"offsite_tmp_{now:yyyyMMddHHmmss}.db");
            byte[] gz;
            long rawSize;
            try
            {
                rawSize = new FileInfo(snapshot).Length;
                gz = Zip(snapshot);
            }
            finally { File.Delete(snapshot); }

            var counts = new
            {
                users = await _db.Users.CountAsync(),
                workouts = await _db.WorkoutSessions.CountAsync(),
            };
            var fileName = $"fitcycle_{now:yyyyMMdd_HHmm}.zip";
            // Railway sets these; naming the source tells copies from different environments apart.
            var source = string.Join(" / ", new[] { Environment.GetEnvironmentVariable("RAILWAY_PROJECT_NAME"), Environment.GetEnvironmentVariable("RAILWAY_ENVIRONMENT_NAME"),
                Environment.GetEnvironmentVariable("RAILWAY_SERVICE_NAME") }.Where(v => !string.IsNullOrWhiteSpace(v)));
            if (source.Length == 0) source = Environment.MachineName;
            var attach = gz.LongLength <= MaxAttachmentBytes;
            var html = $@"<div style=""font-family:-apple-system,Segoe UI,Roboto,sans-serif;max-width:520px"">
<h2 style=""color:#512BD4"">Copia de seguridad de FitCycle</h2>
<p><strong>Origen:</strong> {System.Net.WebUtility.HtmlEncode(source)}<br>
<strong>Fecha:</strong> {now:yyyy-MM-dd HH:mm} UTC<br>
<strong>Usuarios:</strong> {counts.users} · <strong>Entrenamientos:</strong> {counts.workouts}<br>
<strong>Tamaño:</strong> {rawSize / 1024.0:0.#} KB (comprimida {gz.LongLength / 1024.0:0.#} KB)</p>
{(attach
    ? "<p>La copia va adjunta (<code>" + fileName + "</code>). Guárdala: si el servidor pierde el disco, se restaura desde Admin › Copias › <em>Subir copia</em>.</p>"
    : "<p style=\"color:#dc3545\"><strong>La copia es demasiado grande para adjuntarla.</strong> Descárgala desde Admin › Copias de seguridad.</p>")}
</div>";
            await _email.SendWithAttachmentAsync(recipient,
                $"FitCycle · copia de seguridad {now:yyyy-MM-dd} ({source})", html,
                attach ? new EmailAttachment(fileName, gz, "application/zip") : null);

            var ok = new OffsiteStatus(now, now, attach ? null : "Copia demasiado grande para adjuntar", recipient, gz.LongLength, attach);
            WriteStatus(ok);
            _logger.LogInformation("Off-site backup emailed to {Recipient} ({Size} bytes gz, attached={Attached})", recipient, gz.LongLength, attach);
            return ok;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Off-site backup failed");
            var prev = ReadStatus();
            var failed = new OffsiteStatus(prev.LastSuccessAt, now, ex.Message, recipient ?? prev.Recipient, prev.LastSizeBytes, prev.Attached);
            try { WriteStatus(failed); } catch { /* disk problem — nothing else to do */ }
            return failed;
        }
    }
}
