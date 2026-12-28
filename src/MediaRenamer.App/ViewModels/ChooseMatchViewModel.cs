using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Plugin.Abstractions;

namespace MediaRenamer.App.ViewModels;

/// <summary>
/// Candidates offered when the automatic match finds nothing or cannot decide between several results.
/// The searched text can be corrected to look for other candidates.
/// </summary>
public sealed partial class ChooseMatchViewModel : ViewModelBase
{
    private readonly Func<string, Task<IReadOnlyList<ResultItem>>>? _search;
    private int _version;

    public ChooseMatchViewModel(string title, IReadOnlyList<string> files, IEnumerable<ResultItem> candidates,
        Func<string, Task<IReadOnlyList<ResultItem>>>? search = null)
    {
        _search = search;
        Title = title;
        Query = title;
        Files = files.Take(10).Concat(files.Count > 10 ? new[] { $"... and {files.Count - 10} more" } : Array.Empty<string>()).ToList();
        foreach (var c in candidates) Candidates.Add(c);
        Selected = Candidates.FirstOrDefault();
        Status = Candidates.Count == 0 ? "No results. Edit the text above and search again." : "";
    }

    public string Title { get; }
    public IReadOnlyList<string> Files { get; }
    public ObservableCollection<ResultItem> Candidates { get; } = new();

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _status = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private ResultItem? _selected;

    /// <summary>False during a search too, so a candidate of the previous text cannot be confirmed by mistake.</summary>
    public bool HasSelection => Selected is not null && !IsBusy;

    /// <summary>Replaces the candidates with the results for <see cref="Query"/>; a failed search keeps the current ones.</summary>
    [RelayCommand]
    public async Task SearchAsync()
    {
        if (_search is null || string.IsNullOrWhiteSpace(Query)) return;
        var version = ++_version;
        IsBusy = true;
        Status = "Searching...";
        try
        {
            var items = await _search(Query.Trim());
            if (version != _version) return;
            Selected = null;
            Candidates.Clear();
            foreach (var i in items) Candidates.Add(i);
            Selected = Candidates.FirstOrDefault();
            Status = items.Count == 0 ? "No results. Edit the text above and search again." : $"{items.Count} result(s) found.";
        }
        catch (Exception ex)
        {
            if (version == _version) Status = "Search failed: " + ex.Message;
        }
        finally
        {
            if (version == _version) IsBusy = false;
        }
    }

    /// <summary>Hits without cover and type (AniDB) fetch them only when selected, to respect the provider's rate limit.</summary>
    partial void OnSelectedChanged(ResultItem? value) => value?.EnsureDetails();
}
