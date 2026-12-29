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

    /// <summary>
    /// Next to two buttons there is room for one more.
    /// </summary>
    private const int MaximumLinesWithButtons = 3;

    /// <summary>
    /// The least height a finger hits without a look.
    /// </summary>
    private const double FingerSize = 44;

    private static readonly IBrush Panel = new SolidColorBrush(Color.FromArgb(235, 12, 10, 9));
    private static readonly IBrush Line = new SolidColorBrush(Color.FromArgb(255, 68, 64, 60));
    private static readonly IBrush Muted = SolidColorBrush.Parse("#D6D3D1");
    private static readonly IBrush GoBackground = SolidColorBrush.Parse("#6D28D9");
    private static readonly IBrush KeyBackground = SolidColorBrush.Parse("#44403C");
    private static readonly IBrush Text = SolidColorBrush.Parse("#FAFAF9");

    private Border? goButton;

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
    /// <param name="showHint">What to do for more, like the name of a key, or null.</param>
    /// <param name="goHint">What to do to go to it, or null.</param>
    /// <param name="hasFingers">Whether the hints are buttons for a finger.</param>
    public void Update(Notice notice, string? showHint, string? goHint, bool hasFingers)
    {
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(CreateText(notice.Title, 16, Text, FontWeight.SemiBold));
        if (!string.IsNullOrWhiteSpace(notice.Text)) texts.Children.Add(CreateText(notice.Text, 13.5, Muted, FontWeight.Normal, notice.Go != null ? MaximumLinesWithButtons : MaximumLines));

        var row = new DockPanel { HorizontalSpacing = 12, Margin = new Thickness(12, 9, 12, 10) };
        goButton = null;
        var buttons = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (goHint != null && notice.Go != null) buttons.Children.Add(goButton = CreateButton(goHint, GoBackground, hasFingers));
        if (showHint != null && notice.Page != null) buttons.Children.Add(CreateButton(showHint, KeyBackground, hasFingers));
        if (buttons.Children.Count > 0)
        {
            DockPanel.SetDock(buttons, Dock.Right);
            row.Children.Add(buttons);
        }

        row.Children.Add(texts);
        var stripe = new Border { Width = 4, Background = GetColor(notice.Kind) };
        DockPanel.SetDock(stripe, Dock.Left);
        Child = new DockPanel { Children = { stripe, row } };
    }

    /// <summary>
    /// Whether a finger is on the button that goes to it. Everything else leads to the page.
    /// </summary>
    /// <param name="position">Where the finger is, in this drawing.</param>
    public bool IsOnGo(Point position)
    {
        const double slack = 4;

        return goButton is { } button && button.TranslatePoint(default, this) is { } corner && new Rect(corner, button.Bounds.Size).Inflate(slack).Contains(position);
    }

    private static Border CreateButton(string text, IBrush background, bool isForFinger) => new()
    {
        Background = background,
        CornerRadius = new CornerRadius(isForFinger ? 9 : 5),
        Padding = isForFinger ? new Thickness(14, 0) : new Thickness(7, 3),
        MinHeight = isForFinger ? FingerSize : 0,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = isForFinger ? 14 : 12, Foreground = Text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center },
    };

    private static TextBlock CreateText(string text, double size, IBrush color, FontWeight weight, int lines = MaximumLines) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = color,
        TextWrapping = TextWrapping.Wrap,
        MaxLines = lines,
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
