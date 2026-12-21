namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// A browser Web Push subscription (one per installed device/browser). Used to deliver the
/// "rest is over" notification when the phone is locked and the PWA is suspended.
/// </summary>
public class PushSubscriptionEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    /// <summary>Push service URL (Apple/Google/Mozilla/Microsoft) — unique per device.</summary>
    public string Endpoint { get; set; } = string.Empty;
    /// <summary>Browser's P-256 public key (base64url) for payload encryption.</summary>
    public string P256dh { get; set; } = string.Empty;
    /// <summary>Browser's 16-byte auth secret (base64url).</summary>
    public string Auth { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
