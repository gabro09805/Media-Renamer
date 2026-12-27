using System.Runtime.InteropServices;

namespace MediaRenamer.Platform;

/// <summary>The user's well-known folders (Downloads, Desktop, Documents, Music, Videos, Pictures), wherever they were moved.</summary>
public static class UserFolders
{
    private static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");

    public static IReadOnlyList<string> Anchors()
    {
        var list = new List<string?>
        {
            Downloads(),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        return list.Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
            .Select(p => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p!)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? Downloads()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out var ptr) == 0)
                {
                    try { return Marshal.PtrToStringUni(ptr); }
                    finally { Marshal.FreeCoTaskMem(ptr); }
                }
            }
            catch { /* fall back to the usual location */ }
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrEmpty(home) ? null : Path.Combine(home, "Downloads");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
