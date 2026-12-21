using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace FitCycle.Api.Tests;

/// <summary>
/// Boots the REAL FitCycle API (Program.cs, migrations, seed data, JWT auth) against a
/// throwaway SQLite file so tests exercise the exact same pipeline the PWA hits in
/// production: model binding, EF persistence, and JSON serialization included.
/// The DB lives in its own temp folder so its "backups/" sibling is isolated too.
/// </summary>
public class FitCycleApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"fitcycle-e2e-{Guid.NewGuid():N}");

    public string DbPath => Path.Combine(_dir, "fitcycle.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // DATA_DIR would override the connection string (Railway volume support) — make
        // sure the test host never picks up a real database.
        Environment.SetEnvironmentVariable("DATA_DIR", null);
        Directory.CreateDirectory(_dir);
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={DbPath}");
        builder.UseSetting("Backup:Enabled", "false"); // no background scheduler in tests
        builder.UseSetting("Security:AuthRequestsPerMinute", "1000");
        builder.UseSetting("ProgressPhotos:Root", Path.Combine(_dir, "progress-photos"));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort temp cleanup */ }
    }
}
