namespace FitCycle.Infrastructure.Services;

/// <summary>
/// Disk storage for progress photos. Deliberately NOT under the static /uploads folder:
/// these are private body photos, readable only through the owner-checked API.
/// Layout: {Root}/{userId}/{key}.img and {key}_t.img (thumbnail).
/// </summary>
public class ProgressPhotoStore
{
    public const long MaxImageBytes = 8 * 1024 * 1024;
    public const long MaxThumbBytes = 1024 * 1024;
    public static readonly string[] Poses = ["front", "side", "back"];

    public string Root { get; }

    public ProgressPhotoStore(string root)
    {
        Root = root;
        Directory.CreateDirectory(root);
    }

    /// <summary>JPEG, PNG or WebP by magic bytes; null if it's none of them.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return "image/jpeg";
        if (head.Length >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47) return "image/png";
        if (head.Length >= 12 && head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F'
            && head[8] == 'W' && head[9] == 'E' && head[10] == 'B' && head[11] == 'P') return "image/webp";
        return null;
    }

    private string UserDir(int userId) => Path.Combine(Root, userId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Path of a stored file; the key is server-generated (GUID "N"), never user input.</summary>
    public string PathFor(int userId, string key, bool thumb) =>
        Path.Combine(UserDir(userId), thumb ? $"{key}_t.img" : $"{key}.img");

    public async Task<string> SaveAsync(int userId, byte[] image, byte[]? thumb)
    {
        var key = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(UserDir(userId));
        await File.WriteAllBytesAsync(PathFor(userId, key, false), image);
        if (thumb is { Length: > 0 }) await File.WriteAllBytesAsync(PathFor(userId, key, true), thumb);
        return key;
    }

    public void Delete(int userId, string key)
    {
        foreach (var thumb in new[] { false, true })
        {
            var p = PathFor(userId, key, thumb);
            if (File.Exists(p)) File.Delete(p);
        }
    }

    public void DeleteAllForUser(int userId)
    {
        var dir = UserDir(userId);
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
}
