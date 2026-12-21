namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// A personal target: lift X kg on an exercise ("lift"), or reach a body measurement
/// ("measure": weight, waist, bodyFat…). Progress is computed from the user's real logs.
/// Numbers are double, not decimal: SQLite can't aggregate/compare decimals server-side.
/// </summary>
public class GoalEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    /// <summary>lift | measure</summary>
    public string Kind { get; set; } = "lift";
    /// <summary>Exercise name as logged (Spanish catalog name) — lift goals only.</summary>
    public string? ExerciseName { get; set; }
    /// <summary>BodyMeasurement field (weight, waist, bodyFat…) — measure goals only.</summary>
    public string? Field { get; set; }
    public double Target { get; set; }
    /// <summary>Value when the goal was set (measures: decides "lose" vs "gain").</summary>
    public double? StartValue { get; set; }
    public DateTime? Deadline { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? AchievedAt { get; set; }
    /// <summary>The client already celebrated the achievement (confetti shows once).</summary>
    public bool Celebrated { get; set; }
}
