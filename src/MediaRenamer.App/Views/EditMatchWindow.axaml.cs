using Avalonia.Controls;
using Avalonia.Input;
using MediaRenamer.App.ViewModels;
using MediaRenamer.Model;

namespace MediaRenamer.App.Views;

/// <summary>Edit Match dialog: closes with the chosen <see cref="MatchResult"/>, or null when cancelled.</summary>
public partial class EditMatchWindow : Window
{
    public EditMatchWindow()
    {
        InitializeComponent();
        Services.WindowPlacement.Attach(this);
        IgnoreExtraClicksOnSeries();
    }

    /// <summary>
    /// The episodes replace the series under the pointer: one more click (or the end of the double click) on a series
    /// would land on an episode and change the proposed one, so presses right after the switch are ignored.
    /// </summary>
    private void IgnoreExtraClicksOnSeries()
    {
        var shownAt = 0L;
        var ignoring = false;
        EpisodeList.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && EpisodeList.IsVisible) shownAt = Environment.TickCount64;
        };
        EpisodeList.AddHandler(PointerPressedEvent, (_, e) =>
        {
            ignoring = Environment.TickCount64 - shownAt < 500;
            if (ignoring) e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // With touch the selection happens on release.
        EpisodeList.AddHandler(PointerReleasedEvent, (_, e) => { if (ignoring) e.Handled = true; }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    public EditMatchWindow(EditMatchViewModel vm) : this()
    {
        DataContext = vm;
        Title = vm.Title;
    }

    private EditMatchViewModel? Vm => DataContext as EditMatchViewModel;

    private void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Vm?.SearchCommand.Execute(null);
    }

    // Only on a row: a double click on the scroll bar must not open anything.
    private async void OnResultDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Vm is { } vm && Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ListBoxItem>(e.Source as Avalonia.Visual, true) is not null)
            await vm.OpenSelectedSeriesAsync();
    }

    private async void OnResultKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Vm is { } vm) await vm.OpenSelectedSeriesAsync();
    }

    private void OnEpisodeDoubleTapped(object? sender, TappedEventArgs e) => Confirm();

    private void OnOk(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Confirm();

    private void Confirm()
    {
        if (Vm?.Build() is { } match) Close(match);
    }

    private void OnCancel(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close((MatchResult?)null);
}
