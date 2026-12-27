using MediaRenamer.Bindings.Catalog;
using MediaRenamer.Bindings.Formats;
using MediaRenamer.Model;

namespace MediaRenamer.Core.Renaming;

public enum PlanState
{
    Ready,
    Unchanged,
    NoMatch,
    NeedsReview,
    FormatError,
    InvalidPath,
    Collision,
    TargetExists,
}

/// <param name="Root">The folder the format was applied from (library root, base folder or the file's own folder).</param>
public sealed record PlanItem(string Source, string? Target, bool IsSubtitle, PlanState Status, string? Message = null, MatchResult? Match = null, string? Root = null)
{
    public bool CanRename => Status == PlanState.Ready;

    /// <summary>The target holds characters Windows refuses (planned with <see cref="RenameOptions.ReplaceInvalid"/> off).</summary>
    public bool HasInvalidCharacters => Target is not null && PathSanitizer.HasInvalidChars(Target);
}

/// <param name="BaseAnchors">
/// When given (and no library root is set), a relative format is applied from <see cref="BaseFolders.For"/>
/// (the closest of these folders holding the file, else its drive) instead of the file's own folder.
/// </param>
/// <param name="ReplaceInvalid">False keeps characters such as ? or : in the new names, so they can be shown and confirmed before renaming.</param>
public sealed record RenameOptions(string MovieFormat, string SeriesFormat, string? LibraryRoot = null, IReadOnlyCollection<string>? BaseAnchors = null, bool ReplaceInvalid = true)
{
    public string RootFor(string file) =>
        LibraryRoot ?? (BaseAnchors is not null ? BaseFolders.For(file, BaseAnchors) : Path.GetDirectoryName(Path.GetFullPath(file))!);
}

/// <summary>Computes the new path of every file without touching the disk (except existence checks).</summary>
public sealed class RenamePlanner
{
    private const int MaxPath = 259;
    private readonly FormatRenderer _renderer;

    public RenamePlanner(FormatRenderer? renderer = null) => _renderer = renderer ?? new FormatRenderer();

    public IReadOnlyList<PlanItem> Plan(
        IReadOnlyList<MatchResult> matches,
        IReadOnlyList<SubtitleFile> subtitles,
        MatchPreferences prefs,
        RenameOptions options)
    {
        var items = new List<PlanItem>();
        var videoTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // The same targets with invalid characters replaced (only differs when ReplaceInvalid is off).
        var cleanVideoTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var m in matches)
        {
            var src = m.File.Path;
            var standalone = m.File as SubtitleFile;
            var isSub = standalone is not null;
            if (m.Movie is null && m.Episode is null)
            {
                items.Add(new PlanItem(src, null, isSub, PlanState.NoMatch, m.Reasons.FirstOrDefault() ?? "No match.", m));
                continue;
            }

            var format = m.Movie is not null ? options.MovieFormat : options.SeriesFormat;
            var render = _renderer.Render(format, MediaBindingSource.From(m, prefs), options.ReplaceInvalid);
            if (!render.Success)
            {
                items.Add(new PlanItem(src, null, isSub, PlanState.FormatError, render.Error!.Message, m));
                continue;
            }

            var root = options.RootFor(src);
            // A subtitle matched on its own keeps its language/flag tags, e.g. ".it.forced.srt".
            var ext = standalone is not null ? SubtitleSuffix(standalone) : m.File.Extension.Length > 0 ? "." + m.File.Extension : "";
            var target = BuildPath(root, render.Segments, ext, out var error);
            if (target is null)
            {
                items.Add(new PlanItem(src, null, isSub, PlanState.InvalidPath, error, m, root));
                continue;
            }

            // A file already named as Validate would name it is left alone: no "Invalid Characters" step for it.
            var clean = target;
            if (!options.ReplaceInvalid && PathSanitizer.HasInvalidChars(target))
            {
                var fixedRender = _renderer.Render(format, MediaBindingSource.From(m, prefs), replaceInvalid: true);
                clean = fixedRender.Success ? BuildPath(root, fixedRender.Segments, ext, out _) ?? target : target;
                if (SamePath(src, clean)) target = clean;
            }

            if (!isSub)
            {
                videoTargets[Path.GetFullPath(src)] = target;
                cleanVideoTargets[Path.GetFullPath(src)] = clean;
            }
            items.Add(new PlanItem(src, target, isSub, PlanState.Ready, WithInvalidNote(target, string.Join(" ", render.Warnings)), m, root));
        }

        var matchedAlone = matches.Where(m => m.File is SubtitleFile).Select(m => Path.GetFullPath(m.File.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var s in subtitles)
        {
            if (matchedAlone.Contains(Path.GetFullPath(s.Path))) continue;
            if (s.LinkedVideoPath is null || s.Link is LinkConfidence.None)
            {
                items.Add(new PlanItem(s.Path, null, true, PlanState.NeedsReview, "Subtitle not associated with a video."));
                continue;
            }
            if (s.Link == LinkConfidence.Low)
            {
                items.Add(new PlanItem(s.Path, null, true, PlanState.NeedsReview, "Low-confidence association: confirm it manually."));
                continue;
            }
            if (!videoTargets.TryGetValue(Path.GetFullPath(s.LinkedVideoPath), out var videoTarget))
            {
                items.Add(new PlanItem(s.Path, null, true, PlanState.NoMatch, "The linked video has no match."));
                continue;
            }

            var suffix = SubtitleSuffix(s);
            var target = SubtitleTarget(videoTarget, suffix);
            if (PathSanitizer.HasInvalidChars(target) && cleanVideoTargets.TryGetValue(Path.GetFullPath(s.LinkedVideoPath), out var cleanVideo)
                && SubtitleTarget(cleanVideo, suffix) is var cleanSub && SamePath(s.Path, cleanSub))
                target = cleanSub;
            items.Add(new PlanItem(s.Path, target, true, target.Length > MaxPath ? PlanState.InvalidPath : PlanState.Ready,
                target.Length > MaxPath ? "Path too long." : WithInvalidNote(target, null), Root: options.RootFor(s.LinkedVideoPath)));
        }

        return Validate(items);
    }

    private static string SubtitleTarget(string videoTarget, string suffix)
    {
        var target = Path.Combine(Path.GetDirectoryName(videoTarget)!, Path.GetFileNameWithoutExtension(videoTarget) + suffix);
        return target.Length > MaxPath ? ShortenFileName(target, suffix) ?? target : target;
    }

    /// <summary>Exactly the same path (case included), as the "Already has the right name" check.</summary>
    private static bool SamePath(string source, string target) => string.Equals(Path.GetFullPath(source), target, StringComparison.Ordinal);

    private static string? WithInvalidNote(string target, string? message)
    {
        if (!PathSanitizer.HasInvalidChars(target)) return message;
        var chars = string.Join(" ", PathSanitizer.InvalidSpans(target).Select(sp => target[sp.Start]).Distinct().Select(c => c < 32 ? "(control)" : c.ToString()));
        var note = $"Contains characters not allowed in file names: {chars} (fixed with Validate when renaming).";
        return string.IsNullOrWhiteSpace(message) ? note : message + " " + note;
    }

    public static string SubtitleSuffix(SubtitleFile s)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(s.Language)) parts.Add(s.Language!);
        if (s.Forced) parts.Add("forced");
        if (s.Sdh) parts.Add("sdh");
        if (s.Comment) parts.Add("comment");
        parts.AddRange(s.OtherTags);
        return (parts.Count > 0 ? "." + string.Join('.', parts) : "") + "." + s.Extension.ToLowerInvariant();
    }

    private static string? BuildPath(string root, IReadOnlyList<string> segments, string ext, out string? error)
    {
        error = null;
        if (segments.Any(string.IsNullOrWhiteSpace)) { error = "The format produced an empty path segment."; return null; }
        var parts = segments.ToArray();
        // A format starting with a drive ("{drive}/Media/...") is an absolute destination chosen by the user.
        var absolute = OperatingSystem.IsWindows() && PathSanitizer.IsDriveLetter(parts[0]);
        if (absolute && parts.Length == 1) { error = "A drive alone is not a file name: add folders and a name after it."; return null; }
        parts[^1] += ext;

        string full;
        try
        {
            // Joined by hand: Path.Combine would take a segment such as "X: The Movie" for a drive and drop everything before it.
            var sep = Path.DirectorySeparatorChar.ToString();
            full = absolute
                ? Path.GetFullPath(parts[0] + sep + string.Join(sep, parts[1..]))
                : Path.GetFullPath(Path.TrimEndingDirectorySeparator(root) + sep + string.Join(sep, parts));
        }
        catch (Exception ex) { error = ex.Message; return null; }

        var rootFull = Path.GetFullPath(root);
        if (!absolute && (!BaseFolders.IsSameOrUnder(full, rootFull) || string.Equals(Path.TrimEndingDirectorySeparator(full), Path.TrimEndingDirectorySeparator(rootFull), StringComparison.OrdinalIgnoreCase)))
        { error = "The path escapes the destination folder."; return null; }
        if (full.Length > MaxPath)
        {
            // Long titles (often used twice: folder and file name) easily pass MAX_PATH: shorten the end of the
            // file name, which is usually the episode title, rather than refusing the file.
            var shortened = ShortenFileName(full, ext);
            if (shortened is null) { error = $"Path too long ({full.Length} characters), even with a shortened file name."; return null; }
            full = shortened;
        }
        return full;
    }

    private const int MinStemLength = 20;

    private static string? ShortenFileName(string full, string ext)
    {
        var dir = Path.GetDirectoryName(full)!;
        var name = Path.GetFileName(full);
        var stem = name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? name[..^ext.Length] : name;
        var room = MaxPath - (dir.Length + 1) - ext.Length;
        if (room < MinStemLength || room >= stem.Length) return null;

        var cut = stem[..room];
        var space = cut.LastIndexOf(' ');
        if (space >= MinStemLength && space >= room - 20) cut = cut[..space];
        cut = cut.TrimEnd(' ', '.', '-', ',', ';');
        if (cut.Length == 0) return null;
        return Path.Combine(dir, cut + ext);
    }

    private static IReadOnlyList<PlanItem> Validate(List<PlanItem> items)
    {
        var sources = items.Select(i => Path.GetFullPath(i.Source)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PlanItem>();

        foreach (var item in items)
        {
            if (!item.CanRename || item.Target is null) { result.Add(item); continue; }

            var src = Path.GetFullPath(item.Source);
            if (string.Equals(src, item.Target, StringComparison.Ordinal))
            {
                result.Add(item with { Status = PlanState.Unchanged, Message = "Already has the right name." });
                continue;
            }
            if (!seen.TryAdd(item.Target, 1))
            {
                result.Add(item with { Status = PlanState.Collision, Message = "Another file would get the same name." });
                continue;
            }
            // A target that is also a source is freed by the executor; only foreign existing files block.
            var isCaseOnly = string.Equals(src, item.Target, StringComparison.OrdinalIgnoreCase);
            if (!isCaseOnly && !sources.Contains(item.Target) && (File.Exists(item.Target) || Directory.Exists(item.Target)))
            {
                result.Add(item with { Status = PlanState.TargetExists, Message = "A file with this name already exists (never overwritten)." });
                continue;
            }
            result.Add(item);
        }
        return result;
    }
}
