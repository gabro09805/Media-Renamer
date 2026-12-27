using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using MediaRenamer.Bindings.Formats;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Views;

public enum InvalidCharactersChoice
{
    /// <summary>Rename nothing.</summary>
    Cancel,
    /// <summary>Replace the refused characters (":" becomes " - ", "?" is dropped…) and rename everything.</summary>
    Validate,
}

/// <summary>Shown when Rename is pressed and some new names hold characters Windows refuses; they are highlighted in red.</summary>
public sealed class InvalidCharactersWindow : Window
{
    private static readonly IBrush Highlight = new SolidColorBrush(Color.Parse("#E5372B"));

    public InvalidCharactersWindow(IReadOnlyList<PlanItem> invalid)
    {
        Title = "Invalid Characters";
        Width = 1100;
        Height = 420;
        MinWidth = 560;
        MinHeight = 260;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Services.WindowPlacement.Attach(this);

        var header = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = $"{invalid.Count} new name(s) contain characters that are not allowed in file names",
            FontSize = 16, FontWeight = FontWeight.SemiBold,
        });
        header.Children.Add(new TextBlock
        {
            Text = "Validate replaces them (\":\" becomes \" - \", \"?\" is removed…) and renames every file at once.",
            Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
        });
        DockPanel.SetDock(header, Dock.Top);

        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        var validate = new Button { Content = "Validate", IsDefault = true, MinWidth = 110, HorizontalContentAlignment = HorizontalAlignment.Center, Classes = { "accent" } };
        cancel.Click += (_, _) => Close(InvalidCharactersChoice.Cancel);
        validate.Click += (_, _) => Close(InvalidCharactersChoice.Validate);

        var buttons = new DockPanel { Margin = new Thickness(0, 10, 0, 0), LastChildFill = false };
        DockPanel.SetDock(cancel, Dock.Left);
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { validate } };
        DockPanel.SetDock(right, Dock.Right);
        buttons.Children.Add(cancel);
        buttons.Children.Add(right);
        DockPanel.SetDock(buttons, Dock.Bottom);

        var rows = new StackPanel { Spacing = 6, Margin = new Thickness(8) };
        foreach (var item in invalid) rows.Children.Add(BuildRow(item));
        var scroll = new ScrollViewer
        {
            Content = rows,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        Content = new DockPanel
        {
            Margin = new Thickness(14),
            Children =
            {
                header,
                buttons,
                new Border
                {
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)), Child = scroll,
                },
            },
        };
    }

    // The full new path, every refused character on a red background; never wrapped (scroll horizontally).
    private static Control BuildRow(PlanItem item)
    {
        var path = item.Target!;
        var text = new SelectableTextBlock { TextWrapping = TextWrapping.NoWrap, FontSize = 14 };
        var spans = PathSanitizer.InvalidSpans(path);
        var at = 0;
        foreach (var (start, length) in spans)
        {
            if (start > at) text.Inlines!.Add(new Run(path[at..start]));
            var bad = path.Substring(start, length);
            text.Inlines!.Add(new Run(bad.Any(c => c < 32) ? "�" : bad) { Background = Highlight, Foreground = Brushes.White, FontWeight = FontWeight.Bold });
            at = start + length;
        }
        if (at < path.Length) text.Inlines!.Add(new Run(path[at..]));
        ToolTip.SetTip(text, "From: " + item.Source);
        return text;
    }
}
