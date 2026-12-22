namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// Daily "today's workout" push reminder, one row per user. Sent at <see cref="Time"/> in the
/// user's <see cref="TimeZone"/> on days whose routine has exercises, unless a workout was
/// already logged that day. Delivered to every device the user has push enabled on.
/// </summary>
public class WorkoutReminderEntity
{
    public int UserId { get; set; }
    public bool Enabled { get; set; }
    /// <summary>Local time of day, "HH:mm".</summary>
    public string Time { get; set; } = "18:00";
    /// <summary>IANA time zone from the browser, e.g. "Europe/Madrid".</summary>
    public string TimeZone { get; set; } = "UTC";
    /// <summary>UI language for the notification text: es | en | fr.</summary>
    public string Lang { get; set; } = "es";
    /// <summary>Local date ("yyyy-MM-dd") the reminder was last handled (sent or skipped).</summary>
    public string? LastHandledDate { get; set; }
    /// <summary>Weekly summary push on Sunday evening (local time), independent of <see cref="Enabled"/>.</summary>
    public bool WeeklyEnabled { get; set; }
    /// <summary>Monday ("yyyy-MM-dd") of the last week whose summary was handled.</summary>
    public string? WeeklyLastWeek { get; set; }
    public DateTime UpdatedAt { get; set; }
}
