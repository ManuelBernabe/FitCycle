namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// A week the user marked as deload (one row per week). Active while the user's local
/// Monday equals <see cref="WeekStart"/>, so it ends by itself the next Monday.
/// </summary>
public class DeloadWeekEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    /// <summary>Local Monday of the deload week, "yyyy-MM-dd".</summary>
    public string WeekStart { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
