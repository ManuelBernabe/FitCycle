using FitCycle.Infrastructure.Services;

namespace FitCycle.Api;

/// <summary>
/// Runs the backups on a clock instead of only at startup (Railway can go weeks without a
/// restart, so the old "backup on boot" left long gaps). Every hour: make today's local
/// copy if missing, and email an off-site copy when the last one is 24 h old.
/// Disable with Backup__Enabled=false.
/// </summary>
public class BackupScheduler : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan OffsiteEvery = TimeSpan.FromHours(24);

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
                if (backups.OffsiteDue(OffsiteEvery))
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
