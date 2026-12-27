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
    public void Details_keep_the_search_year_and_kind_when_they_have_none()
    {
        var item = new ResultItem(new SearchResult(Ref, TitleSet.Empty, 2026, "Series"), "x");
        item.UseDetails(new Series { Source = Ref });
        Assert.Equal("Series · 2026", item.Subtitle);
    }
}
