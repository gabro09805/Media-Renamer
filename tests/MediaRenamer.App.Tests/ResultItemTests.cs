using MediaRenamer.App.ViewModels;
using MediaRenamer.Model;
using MediaRenamer.Plugin.Abstractions;

namespace MediaRenamer.App.Tests;

public class ResultItemTests
{
    private static readonly ProviderRef Ref = new("anidb", ProviderMode.Episode, "61");

    [Fact]
    public async Task Selecting_a_hit_without_type_fills_type_and_year_from_the_details()
    {
        var calls = 0;
        var item = new ResultItem(new SearchResult(Ref, TitleSet.Empty, null, ""), "Ghost in the Shell",
            resolveDetails: () => { calls++; return Task.FromResult<MediaEntity?>(new Series { Source = Ref, TypeName = "Movie", YearOverride = 1995 }); });
        Assert.Equal("", item.Subtitle);

        var chooser = new ChooseMatchViewModel("Ghost in the shell", new[] { "a.mkv" }, new[] { item });
        await Task.Yield();
        item.EnsureDetails(); // a second request is ignored

        Assert.Same(item, chooser.Selected);
        Assert.Equal(1, calls);
        Assert.Equal("Movie · 1995", item.Subtitle);
    }

    [Fact]
    public async Task Searching_another_text_replaces_the_candidates()
    {
        var searched = new List<string>();
        var found = new ResultItem(new SearchResult(Ref, TitleSet.Empty, 1995, "Series"), "Right");
        var chooser = new ChooseMatchViewModel("wrong", new[] { "a.mkv" }, Array.Empty<ResultItem>(), text =>
        {
            searched.Add(text);
            return text == "fail" ? throw new InvalidOperationException("offline")
                : Task.FromResult<IReadOnlyList<ResultItem>>(text == "right" ? new[] { found } : Array.Empty<ResultItem>());
        });
        Assert.Equal("wrong", chooser.Query);
        Assert.False(chooser.HasSelection);

        chooser.Query = " right ";
        await chooser.SearchAsync();
        Assert.Same(found, chooser.Selected);
        Assert.True(chooser.HasSelection);

        chooser.Query = "fail";
        await chooser.SearchAsync();
        Assert.Contains("offline", chooser.Status);
        Assert.Same(found, Assert.Single(chooser.Candidates));

        chooser.Query = "nothing";
        await chooser.SearchAsync();
        Assert.Empty(chooser.Candidates);
        Assert.False(chooser.HasSelection);
        Assert.Equal(new[] { "right", "fail", "nothing" }, searched);
    }

    [Fact]
    public void Details_keep_the_search_year_and_kind_when_they_have_none()
    {
        var item = new ResultItem(new SearchResult(Ref, TitleSet.Empty, 2026, "Series"), "x");
        item.UseDetails(new Series { Source = Ref });
        Assert.Equal("Series · 2026", item.Subtitle);
    }
}
