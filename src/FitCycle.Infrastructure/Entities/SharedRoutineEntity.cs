namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// A routine shared by link: a snapshot of the owner's week (or one day) taken when the link
/// was made, so later edits don't change what the link gives. Weights are left out — each
/// person lifts their own. Deleting the row revokes the link.
/// </summary>
public class SharedRoutineEntity
{
    public int Id { get; set; }
    /// <summary>Random URL-safe code in the link (#share/CODE).</summary>
    public string Code { get; set; } = string.Empty;
    public int UserId { get; set; }
    /// <summary>Day shared (0 = Sunday … 6 = Saturday); null = the whole week.</summary>
    public int? Day { get; set; }
    /// <summary>JSON list of SharedRoutineDay.</summary>
    public string DataJson { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    /// <summary>Times someone added it to their routine.</summary>
    public int ImportCount { get; set; }
}
