namespace MediaRenamer.Core.Renaming;

/// <summary>
/// Where a relative format lands: the closest "anchor" folder holding the file (Downloads, Desktop, Documents…),
/// or the root of its drive when none does. "Download/New folder/ep.mkv" and "Download/ep.mkv" both resolve to "Download".
/// </summary>
public static class BaseFolders
{
    public static string For(string file, IReadOnlyCollection<string> anchors)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        string? best = null;
        foreach (var a in anchors)
        {
            if (string.IsNullOrWhiteSpace(a)) continue;
            var anchor = Path.TrimEndingDirectorySeparator(Path.GetFullPath(a));
            if (IsSameOrUnder(dir, anchor) && (best is null || anchor.Length > best.Length)) best = anchor;
        }
        return best ?? Path.GetPathRoot(dir)!;
    }

    public static bool IsSameOrUnder(string dir, string root)
    {
        var d = Path.TrimEndingDirectorySeparator(dir);
        var r = Path.TrimEndingDirectorySeparator(root);
        if (string.Equals(d, r, StringComparison.OrdinalIgnoreCase)) return true;
        var prefix = r.EndsWith(Path.DirectorySeparatorChar) ? r : r + Path.DirectorySeparatorChar;
        return d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
