using System.Collections.Concurrent;
using FitCycle.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Api.Push;

/// <summary>
/// Sends the "rest is over" push at the end of a rest, so it rings even when the phone is
/// locked and iOS has suspended the PWA. One pending notice per device (subscription):
/// a new rest replaces the previous one; skipping the rest cancels it. Kept in memory —
/// a redeploy mid-rest just loses that one notice (the in-app timer still works).
/// </summary>
public sealed class RestPushScheduler(IServiceScopeFactory scopes, ILogger<RestPushScheduler> logger) : BackgroundService
{
    /// <summary>
    /// The push goes out a little after the rest ends: if the app is open it ends the rest
    /// itself and cancels first, so a visible app doesn't also get a banner.
    /// </summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(1.5);

    public static TimeSpan YoungRetryDelay { get; set; } = TimeSpan.FromSeconds(3);

    private sealed record Pending(DateTime DueUtc, string PayloadJson);

    private readonly ConcurrentDictionary<int, Pending> _pending = new();

    public DateTime Schedule(int subscriptionId, TimeSpan delay, string payloadJson)
    {
        var due = DateTime.UtcNow + delay + Grace;
        _pending[subscriptionId] = new Pending(due, payloadJson);
        logger.LogInformation("[PUSH] rest notice for device {Id} in {Seconds:0}s", subscriptionId, delay.TotalSeconds);
        return due;
    }

    public bool Cancel(int subscriptionId)
    {
        var removed = _pending.TryRemove(subscriptionId, out _);
        if (removed) logger.LogInformation("[PUSH] rest notice for device {Id} cancelled", subscriptionId);
        return removed;
    }

    public bool IsScheduled(int subscriptionId) => _pending.ContainsKey(subscriptionId);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = DateTime.UtcNow;
            foreach (var (subId, item) in _pending)
            {
                if (item.DueUtc > now) continue;
                // Remove only this exact entry: a rest rescheduled in the meantime survives.
                if (!_pending.TryRemove(KeyValuePair.Create(subId, item))) continue;
                _ = SendAsync(subId, item.PayloadJson, stoppingToken);
            }
        }
    }

    public async Task<PushResult> SendAsync(int subscriptionId, string payloadJson, CancellationToken ct, int ttlSeconds = 120)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<FitCycleDbContext>();
            var sender = scope.ServiceProvider.GetRequiredService<IPushSender>();
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Id == subscriptionId, ct);
            if (sub is null) return PushResult.Gone;
            // Short TTL by default: a "rest over" notice delivered minutes late is noise, not help.
            var result = await sender.SendAsync(sub, payloadJson, ttlSeconds, ct);
            // A brand-new subscription can answer 410 for a few seconds while the push
            // service propagates it (seen with FCM): retry once and never drop a young one.
            var young = DateTime.UtcNow - sub.CreatedAt < TimeSpan.FromMinutes(2);
            if (result == PushResult.Gone && young)
            {
                await Task.Delay(YoungRetryDelay, ct);
                result = await sender.SendAsync(sub, payloadJson, ttlSeconds, ct);
                if (result == PushResult.Gone) return PushResult.Failed;
            }
            logger.LogInformation("[PUSH] sent to device {Id} ({Host}): {Result}", subscriptionId, new Uri(sub.Endpoint).Host, result);
            if (result == PushResult.Gone)
            {
                db.PushSubscriptions.Remove(sub);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Removed expired push subscription {Id}", subscriptionId);
            }
            return result;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Rest push {Id} failed", subscriptionId);
            return PushResult.Failed;
        }
    }
}
