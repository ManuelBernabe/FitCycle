using System.Collections.Concurrent;

namespace FitCycle.Infrastructure.Services;

/// <summary>
/// Brute-force protection for sign-in. Counts FAILED attempts only (a user typing the right
/// password is never slowed down), per account and per client IP, inside a sliding window.
/// Past the limit the key is locked until the window clears. In memory on purpose: a restart
/// resets it, which is acceptable for a single-instance app and needs no schema.
/// </summary>
public class LoginAttemptLimiter
{
    public int MaxFailuresPerAccount { get; init; } = 5;
    public int MaxFailuresPerIp { get; init; } = 20;
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, List<DateTime>> _failures = new();
    private readonly Func<DateTime> _clock;

    public LoginAttemptLimiter(Func<DateTime>? clock = null) => _clock = clock ?? (() => DateTime.UtcNow);

    private static string AccountKey(string username) => "u:" + username.Trim().ToLowerInvariant();
    private static string IpKey(string ip) => "ip:" + ip;

    /// <summary>Time left before another attempt is allowed, or null when not locked.</summary>
    public TimeSpan? GetLockout(string? username, string? ip)
    {
        TimeSpan? worst = null;
        void Check(string key, int max)
        {
            var left = LockLeft(key, max);
            if (left is not null && (worst is null || left > worst)) worst = left;
        }
        if (!string.IsNullOrWhiteSpace(username)) Check(AccountKey(username), MaxFailuresPerAccount);
        if (!string.IsNullOrWhiteSpace(ip)) Check(IpKey(ip), MaxFailuresPerIp);
        return worst;
    }

    public void RecordFailure(string? username, string? ip)
    {
        var now = _clock();
        if (!string.IsNullOrWhiteSpace(username)) Add(AccountKey(username), now);
        if (!string.IsNullOrWhiteSpace(ip)) Add(IpKey(ip), now);
    }

    /// <summary>A successful sign-in clears the account's failures (not the IP's).</summary>
    public void RecordSuccess(string? username)
    {
        if (!string.IsNullOrWhiteSpace(username)) _failures.TryRemove(AccountKey(username), out _);
    }

    private void Add(string key, DateTime now)
    {
        var list = _failures.GetOrAdd(key, _ => new List<DateTime>());
        lock (list)
        {
            list.RemoveAll(t => now - t >= Window);
            list.Add(now);
        }
        if (_failures.Count > 10_000) Sweep(now);
    }

    private TimeSpan? LockLeft(string key, int max)
    {
        if (!_failures.TryGetValue(key, out var list)) return null;
        var now = _clock();
        lock (list)
        {
            list.RemoveAll(t => now - t >= Window);
            if (list.Count < max) return null;
            // Unlocks when enough failures age out to drop below the limit.
            var unlockAt = list[list.Count - max] + Window;
            return unlockAt > now ? unlockAt - now : null;
        }
    }

    private void Sweep(DateTime now)
    {
        foreach (var (key, list) in _failures)
        {
            lock (list)
            {
                list.RemoveAll(t => now - t >= Window);
                if (list.Count == 0) _failures.TryRemove(key, out _);
            }
        }
    }
}
