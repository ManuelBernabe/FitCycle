namespace FitCycle.Infrastructure.Entities;

/// <summary>
/// A body progress photo. The image itself lives on disk (ProgressPhotoStore, outside the
/// public /uploads folder) as {root}/{UserId}/{FileKey}.jpg plus a _t thumbnail; it is only
/// served through an authenticated endpoint that checks ownership.
/// </summary>
public class ProgressPhotoEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    /// <summary>Day the photo shows (date part only, UTC midnight).</summary>
    public DateTime TakenAt { get; set; }
    /// <summary>front | side | back</summary>
    public string Pose { get; set; } = "front";
    public string FileKey { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
}
