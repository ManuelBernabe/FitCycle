using FitCycle.Infrastructure.Services;

namespace FitCycle.Api;

/// <summary>
/// Runs the backups on a clock instead of only at startup (Railway can go weeks without a
/// restart, so the old "backup on boot" left long gaps). Every hour: make today's local
/// copy if missing, and email an off-site copy when the last one is Backup:OffsiteEveryDays old
/// (default 7 = weekly). Disable with Backup__Enabled=false.
/// </summary>
public class BackupScheduler : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    /// <summary>Days between emailed off-site copies (Backup:OffsiteEveryDays, default 7, min 1).</summary>
    public static int OffsiteEveryDays(IConfiguration config) => Math.Max(1, config.GetValue("Backup:OffsiteEveryDays", 7));

    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<BackupScheduler> _logger;

    public BackupScheduler(IServiceScopeFactory scopes, IConfiguration config, ILogger<BackupScheduler> logger)
    {
        _scopes = scopes;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_config.GetValue("Backup:Enabled", true)) return;
        try { await Task.Delay(InitialDelay, stoppingToken); } catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var backups = scope.ServiceProvider.GetRequiredService<DatabaseBackupService>();
                backups.EnsureDailyLocalBackup();
                if (backups.OffsiteDue(TimeSpan.FromDays(OffsiteEveryDays(_config))))
                    await backups.SendOffsiteAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Scheduled backup run failed");
            }

            try { await Task.Delay(Interval, stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }
}
