using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sidekick.Common.Notices;

namespace Sidekick.Avalonia.Notices;

/// <summary>
/// Draws a message above the game: a color for what it is about, a title, and one more line.
/// </summary>
public class NoticeFace : Border
{
    /// <summary>
    /// The widest it gets, in device independent units. Longer texts take a second line.
    /// </summary>
    public const double MaximumWidth = 460;

    private const int MaximumLines = 2;

    private static readonly IBrush Panel = new SolidColorBrush(Color.FromArgb(235, 12, 10, 9));
    private static readonly IBrush Line = new SolidColorBrush(Color.FromArgb(255, 68, 64, 60));
    private static readonly IBrush Muted = SolidColorBrush.Parse("#D6D3D1");
    private static readonly IBrush KeyBackground = SolidColorBrush.Parse("#44403C");
    private static readonly IBrush Text = SolidColorBrush.Parse("#FAFAF9");

    /// <summary>
    /// Creates the drawing.
    /// </summary>
    public NoticeFace()
    {
        Background = Panel;
        BorderBrush = Line;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(10);
        ClipToBounds = true;
        MaxWidth = MaximumWidth;
        Opacity = 0;
        Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(180) }];
    }

    /// <summary>
    /// Shows a message.
    /// </summary>
    /// <param name="notice">The message.</param>
    /// <param name="hint">What to do for more, like the name of a key, or null.</param>
    public void Update(Notice notice, string? hint)
    {
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(CreateText(notice.Title, 16, Text, FontWeight.SemiBold));
        if (!string.IsNullOrWhiteSpace(notice.Text)) texts.Children.Add(CreateText(notice.Text, 13.5, Muted, FontWeight.Normal));

        var row = new DockPanel { HorizontalSpacing = 12, Margin = new Thickness(12, 9, 12, 10) };
        if (hint != null && notice.Page != null)
        {
            var key = new Border
            {
                Background = KeyBackground,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = hint, FontSize = 12, Foreground = Text },
            };
            DockPanel.SetDock(key, Dock.Right);
            row.Children.Add(key);
        }

        row.Children.Add(texts);
        var stripe = new Border { Width = 4, Background = GetColor(notice.Kind) };
        DockPanel.SetDock(stripe, Dock.Left);
        Child = new DockPanel { Children = { stripe, row } };
    }

    private static TextBlock CreateText(string text, double size, IBrush color, FontWeight weight) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = color,
        TextWrapping = TextWrapping.Wrap,
        MaxLines = MaximumLines,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static IBrush GetColor(NoticeKind kind) => SolidColorBrush.Parse(kind switch
    {
        NoticeKind.Build => "#8B5CF6",
        NoticeKind.Area => "#10B981",
        NoticeKind.Money => "#EAB308",
        _ => "#0EA5E9",
    });
}
