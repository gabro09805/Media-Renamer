using MediaRenamer.Core.Renaming;
using MediaRenamer.Model;

namespace MediaRenamer.Core.Tests;

/// <summary>Relative formats land in the closest well-known folder (Downloads…) and emptied source folders are removed.</summary>
public class BaseFolderTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mr-" + Guid.NewGuid().ToString("N"))).FullName;
    private string Downloads => Path.Combine(_dir, "Download");
    private string[] Anchors => new[] { Downloads };
    public void Dispose() => Directory.Delete(_dir, true);

    private string Touch(string relative, string content = "x")
    {
        var p = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
        return p;
    }

    private static MatchResult Ep(string path, int ep) => new()
    {
        File = new MediaFile { Path = path },
        Series = new Series { Source = new("f", ProviderMode.Episode, "1"), Titles = Fx.Titles("Anime"), ReleaseDate = new DateOnly(2020, 1, 1) },
        Episode = new Episode { Source = new("f", ProviderMode.Episode, "1"), Titles = Fx.Titles("Ep"), Number = new Numbering(1, ep) },
    };

    private RenameOptions Options(string? library = null, string series = "{n}/Season {s00}/{n} - {s00e00}") =>
        new("{n}", series, library, Anchors);

    private IReadOnlyList<PlanItem> Plan(RenameOptions options, params string[] files) =>
        new RenamePlanner().Plan(files.Select((f, i) => Ep(f, i + 1)).ToList(), Array.Empty<SubtitleFile>(), new MatchPreferences(), options);

    private string Expected(int ep) => Path.Combine(Downloads, "Anime", "Season 01", $"Anime - S01E{ep:00}.mkv");

    [Fact]
    public void A_file_in_a_sub_folder_of_downloads_lands_in_downloads()
    {
        var plan = Plan(Options(), Touch(@"Download\Nuova Cartella\episodio.mkv"));
        Assert.Equal(PlanState.Ready, plan[0].Status);
        Assert.Equal(Expected(1), plan[0].Target);
        Assert.Equal(Downloads, plan[0].Root);
    }

    [Fact]
    public void A_file_directly_in_downloads_lands_in_downloads()
    {
        var plan = Plan(Options(), Touch(@"Download\episodio.mkv"));
        Assert.Equal(Expected(1), plan[0].Target);
    }

    [Fact]
    public void A_file_outside_every_known_folder_lands_on_its_drive()
    {
        var file = Touch(@"Altro\episodio.mkv");
        var drive = Path.GetPathRoot(file)!;
        Assert.Equal(drive, BaseFolders.For(file, Anchors));
        var plan = Plan(Options(), file);
        Assert.Equal(PlanState.Ready, plan[0].Status);
        Assert.Equal(Path.Combine(drive, "Anime", "Season 01", "Anime - S01E01.mkv"), plan[0].Target);
    }

    [Fact]
    public void The_closest_known_folder_wins()
    {
        var nested = Path.Combine(Downloads, "Inner");
        Assert.Equal(nested, BaseFolders.For(Path.Combine(nested, "x", "ep.mkv"), new[] { Downloads, nested }));
    }

    [Fact]
    public void Library_root_and_drive_formats_still_take_precedence()
    {
        var file = Touch(@"Download\Nuova Cartella\episodio.mkv");
        var library = Path.Combine(_dir, "Library");
        Assert.Equal(Path.Combine(library, "Anime", "Season 01", "Anime - S01E01.mkv"), Plan(Options(library), file)[0].Target);

        var drive = Path.GetPathRoot(file)!.TrimEnd('\\');
        var absolute = Plan(Options(series: "{drive}/MediaRenamerTest/{n}"), file);
        Assert.Equal(Path.Combine(drive + "\\", "MediaRenamerTest", "Anime.mkv"), absolute[0].Target);
    }

    [Fact]
    public void Emptied_source_folders_are_removed_but_never_the_base_folder()
    {
        var a = Touch(@"Download\Nuova Cartella\Sub\ep1.mkv");
        var b = Touch(@"Download\Nuova Cartella\ep2.mkv");
        Directory.CreateDirectory(Path.Combine(Downloads, "Nuova Cartella", "Vuota")); // an empty sub-folder does not keep it

        var outcome = new RenameExecutor().Execute(Plan(Options(), a, b), cleanupAnchors: Anchors);

        Assert.Equal(2, outcome.Renamed);
        Assert.True(File.Exists(Expected(1)) && File.Exists(Expected(2)));
        Assert.False(Directory.Exists(Path.Combine(Downloads, "Nuova Cartella")));
        Assert.True(Directory.Exists(Downloads));
    }

    [Fact]
    public void A_folder_that_still_holds_files_is_kept()
    {
        var a = Touch(@"Download\Nuova Cartella\ep1.mkv");
        Touch(@"Download\Nuova Cartella\info.nfo");
        var hidden = Touch(@"Download\Altra\Thumbs.db");
        File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.System);
        var c = Touch(@"Download\Altra\ep2.mkv");

        var outcome = new RenameExecutor().Execute(Plan(Options(), a, c), cleanupAnchors: Anchors);

        Assert.Equal(2, outcome.Renamed);
        Assert.Empty(outcome.RemovedFolders);
        Assert.True(File.Exists(Path.Combine(Downloads, "Nuova Cartella", "info.nfo")));
        Assert.True(File.Exists(hidden));
    }

    [Fact]
    public void Without_anchors_nothing_is_removed()
    {
        var a = Touch(@"Download\Nuova Cartella\ep1.mkv");
        var plan = new RenamePlanner().Plan(new[] { Ep(a, 1) }, Array.Empty<SubtitleFile>(), new MatchPreferences(),
            new RenameOptions("{n}", "{n}/Season {s00}/{n} - {s00e00}", Path.Combine(_dir, "Library")));
        var outcome = new RenameExecutor().Execute(plan);
        Assert.Equal(1, outcome.Renamed);
        Assert.True(Directory.Exists(Path.Combine(Downloads, "Nuova Cartella")));
    }

    [Fact]
    public void Undo_brings_back_a_removed_folder()
    {
        var a = Touch(@"Download\Nuova Cartella\ep1.mkv");
        var journal = Path.Combine(_dir, "journal.json");
        var executor = new RenameExecutor();
        executor.Execute(Plan(Options(), a), journal, Anchors);
        Assert.False(Directory.Exists(Path.Combine(Downloads, "Nuova Cartella")));

        executor.Undo(journal);
        Assert.True(File.Exists(a));
    }
}

/// <summary>The preview keeps characters Windows refuses so they can be shown; Validate replaces them.</summary>
public class InvalidCharacterTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mr-" + Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private MatchResult Ep(string show, string title)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".mkv");
        File.WriteAllText(path, "x");
        return new()
        {
            File = new MediaFile { Path = path },
            Series = new Series { Source = new("f", ProviderMode.Episode, "1"), Titles = Fx.Titles(show), ReleaseDate = new DateOnly(2020, 1, 1) },
            Episode = new Episode { Source = new("f", ProviderMode.Episode, "1"), Titles = Fx.Titles(title), Number = new Numbering(1, 1) },
        };
    }

    private IReadOnlyList<PlanItem> Plan(MatchResult m, bool replace, string? root = null) =>
        new RenamePlanner().Plan(new[] { m }, Array.Empty<SubtitleFile>(), new MatchPreferences(),
            new RenameOptions("{n}", "{n}/{n} - {s00e00} - {t}", LibraryRoot: root, ReplaceInvalid: replace));

    [Fact]
    public void Preview_keeps_the_refused_characters_and_flags_them()
    {
        var m = Ep("So What's Wrong with Getting Reborn as a Goblin?", "Re: Start");
        var plan = Plan(m, replace: false);
        Assert.Equal(PlanState.Ready, plan[0].Status);
        Assert.True(plan[0].HasInvalidCharacters);
        Assert.Equal(Path.Combine(_dir, "So What's Wrong with Getting Reborn as a Goblin?", "So What's Wrong with Getting Reborn as a Goblin? - S01E01 - Re: Start.mkv"), plan[0].Target);
        Assert.Contains("?", plan[0].Message);

        var spans = MediaRenamer.Bindings.Formats.PathSanitizer.InvalidSpans(plan[0].Target!);
        Assert.Equal(2, spans.Count(s => plan[0].Target![s.Start] == '?'));
        Assert.Single(spans, s => plan[0].Target![s.Start] == ':');
    }

    [Fact]
    public void Validate_replaces_them()
    {
        var plan = Plan(Ep("Goblin?", "Re: Start"), replace: true);
        Assert.False(plan[0].HasInvalidCharacters);
        Assert.Equal(Path.Combine(_dir, "Goblin", "Goblin - S01E01 - Re - Start.mkv"), plan[0].Target);
    }

    [Fact]
    public void A_title_starting_like_a_drive_is_not_taken_for_one()
    {
        var plan = Plan(Ep("X: The Series", "Pilot"), replace: false);
        Assert.Equal(PlanState.Ready, plan[0].Status);
        Assert.StartsWith(_dir, plan[0].Target);
        Assert.Contains("X: The Series", plan[0].Target);
    }

    private MatchResult Named(MatchResult m, string relative)
    {
        var path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Move(m.File.Path, path);
        return m with { File = new MediaFile { Path = path } };
    }

    [Fact]
    public void A_file_already_named_as_validate_would_name_it_is_unchanged()
    {
        var m = Named(Ep("Goblin?", "Re: Start"), Path.Combine("Goblin", "Goblin - S01E01 - Re - Start.mkv"));
        var plan = Plan(m, replace: false, root: _dir);
        Assert.Equal(PlanState.Unchanged, plan[0].Status);
        Assert.Equal(m.File.Path, plan[0].Target);
        Assert.False(plan[0].HasInvalidCharacters);
    }

    [Fact]
    public void A_file_already_named_exactly_is_unchanged()
    {
        var m = Named(Ep("Goblin", "Start"), Path.Combine("Goblin", "Goblin - S01E01 - Start.mkv"));
        Assert.Equal(PlanState.Unchanged, Plan(m, replace: false, root: _dir)[0].Status);
    }

    [Fact]
    public void A_different_case_is_not_the_same_name()
    {
        var m = Named(Ep("Goblin?", "Re: Start"), Path.Combine("Goblin", "goblin - S01E01 - Re - Start.mkv"));
        var plan = Plan(m, replace: false, root: _dir);
        Assert.Equal(PlanState.Ready, plan[0].Status);
        Assert.True(plan[0].HasInvalidCharacters);
    }

    [Fact]
    public void A_linked_subtitle_already_named_as_validate_would_name_it_is_unchanged()
    {
        var m = Named(Ep("Goblin?", "Re: Start"), Path.Combine("Goblin", "Goblin - S01E01 - Re - Start.mkv"));
        var subPath = Path.Combine(_dir, "Goblin", "Goblin - S01E01 - Re - Start.it.srt");
        File.WriteAllText(subPath, "x");
        var sub = new SubtitleFile { Path = subPath, Language = "it", Format = SubtitleFormat.Srt, LinkedVideoPath = m.File.Path, Link = LinkConfidence.High };
        var plan = new RenamePlanner().Plan(new[] { m }, new[] { sub }, new MatchPreferences(),
            new RenameOptions("{n}", "{n}/{n} - {s00e00} - {t}", LibraryRoot: _dir, ReplaceInvalid: false));
        Assert.All(plan, p => Assert.Equal(PlanState.Unchanged, p.Status));
    }

    [Fact]
    public void The_drive_colon_is_not_flagged()
    {
        Assert.Empty(MediaRenamer.Bindings.Formats.PathSanitizer.InvalidSpans(@"C:\Users\x\Show - S01E01.mkv"));
    }
}
