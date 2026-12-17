namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// One refresh token per signed-in device (login). Before this table the user had a single
/// RefreshToken column, so logging in on a second device — or two requests refreshing at
/// the same time — silently invalidated the other session and the PWA dropped to #login.
/// Only the SHA-256 hash is stored. Rotation keeps the chain (ReplacedAt) so a client whose
/// refresh response got lost (iOS suspending the app mid-request) can still use the previous
/// token for a short grace window instead of being logged out.
/// </summary>
public class RefreshTokenEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? ReplacedAt { get; set; }
}
