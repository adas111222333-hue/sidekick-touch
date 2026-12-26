using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Sidekick.Builds;
using Sidekick.Builds.Advice;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// Draws the panel with the next steps of the build. Everything that reacts to a finger has its action in its tag.
/// </summary>
public class BuildHudFace : Border
{
    /// <summary>
    /// The width of the panel, in device independent units.
    /// </summary>
    public const double PanelWidth = 312;

    private const int MaximumSteps = 4;

    private const double IconSize = 34;

    private static readonly IBrush Panel = new SolidColorBrush(Color.FromArgb(225, 12, 10, 9));
    private static readonly IBrush Row = new SolidColorBrush(Color.FromArgb(150, 41, 37, 36));
    private static readonly IBrush Line = new SolidColorBrush(Color.FromArgb(255, 68, 64, 60));
    private static readonly IBrush Muted = SolidColorBrush.Parse("#A8A29E");
    private static readonly IBrush Text = SolidColorBrush.Parse("#F5F5F4");
    private static readonly IBrush Warning = SolidColorBrush.Parse("#F87171");
    private static readonly IBrush Spirit = SolidColorBrush.Parse("#8B5CF6");
    private static readonly IBrush Accent = SolidColorBrush.Parse("#6D28D9");

    /// <summary>
    /// Raised when a step is tapped, to read more about it.
    /// </summary>
    public event Action<NextStep>? Opened;

    /// <summary>
    /// Raised when a step is ticked.
    /// </summary>
    public event Action<NextStep>? Ticked;

    /// <summary>
    /// Raised when the panel should be folded or unfolded.
    /// </summary>
    public event Action? Folded;

    /// <summary>
    /// Raised when the last tick should be taken back.
    /// </summary>
    public event Action? Undone;

    /// <summary>
    /// Gets or sets what finds the picture of a step, or null for one without a picture.
    /// </summary>
    public Func<NextStep, IImage?>? GetIcon { get; set; }

    /// <summary>
    /// Shows the advice.
    /// </summary>
    /// <param name="advice">The advice.</param>
    /// <param name="isFolded">Whether only the top is shown.</param>
    /// <param name="tick">What was ticked just now and can be taken back, or null.</param>
    public void Update(BuildAdvice advice, bool isFolded, UndoableTick? tick)
    {
        Background = Panel;
        BorderBrush = Line;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(10);
        Padding = new Thickness(6);
        Width = isFolded ? double.NaN : PanelWidth;

        var content = new StackPanel { Spacing = 5 };
        content.Children.Add(CreateHeader(advice, isFolded));
        if (!isFolded)
        {
            foreach (var step in advice.NextSteps.Where(step => !step.IsDone).Take(MaximumSteps))
            {
                content.Children.Add(CreateStep(step));
            }

            if (advice.NextSteps.All(step => step.IsDone))
            {
                content.Children.Add(new TextBlock { Text = "All done for now", Foreground = Muted, FontSize = 14, Margin = new Thickness(8, 4) });
            }

            if (tick != null)
            {
                content.Children.Add(CreateUndo(tick));
            }

            if (advice.Spirit is { NeededForStage: > 0 } or { Available: > 0 })
            {
                content.Children.Add(CreateSpirit(advice.Spirit));
            }
        }

        Child = content;
    }

    private Border CreateHeader(BuildAdvice advice, bool isFolded)
    {
        var count = advice.NextSteps.Count(step => step is { IsDone: false, Urgency: StepUrgency.Now });
        var title = new TextBlock
        {
            Text = $"Level {advice.Character.Level} · {advice.Stage.Name}",
            Foreground = Text,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = isFolded ? 170 : 210,
        };
        var badge = new Border
        {
            Background = count > 0 ? Spirit : Line,
            CornerRadius = new CornerRadius(11),
            MinWidth = 22,
            Height = 22,
            Padding = new Thickness(6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = count.ToString(), Foreground = Text, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var arrow = CreateIcon(isFolded ? "M6,9 L12,15 L18,9" : "M6,15 L12,9 L18,15", Muted, 20);
        var row = new DockPanel { Height = 36, HorizontalSpacing = 8, Margin = new Thickness(6, 0), LastChildFill = false };
        DockPanel.SetDock(arrow, Dock.Right);
        DockPanel.SetDock(badge, Dock.Right);
        row.Children.Add(arrow);
        row.Children.Add(badge);
        row.Children.Add(title);
        return new Border { Background = Brushes.Transparent, Child = row, Tag = () => Folded?.Invoke() };
    }

    private DockPanel CreateUndo(UndoableTick tick)
    {
        var button = new Border
        {
            Background = Accent,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 0),
            Height = 40,
            Tag = () => Undone?.Invoke(),
            Child = new TextBlock { Text = "Undo", Foreground = Text, FontSize = 14, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
        };
        DockPanel.SetDock(button, Dock.Right);
        return new DockPanel
        {
            HorizontalSpacing = 8,
            Margin = new Thickness(8, 0, 0, 0),
            Children =
            {
                button,
                new TextBlock { Text = $"Saved: {tick.Title}", Foreground = Muted, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
    }

    private Border CreateStep(NextStep step)
    {
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        texts.Children.Add(new TextBlock { Text = step.Title, Foreground = Text, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis });
        if ((step.Detail ?? step.When) is { } detail)
        {
            texts.Children.Add(new TextBlock { Text = detail, Foreground = Muted, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis });
        }

        var row = new DockPanel { HorizontalSpacing = 8 };
        if (step.CanTick)
        {
            var tick = new Border
            {
                Width = 42,
                Background = Brushes.Transparent,
                Tag = () => Ticked?.Invoke(step),
                Child = new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(15),
                    BorderBrush = Muted,
                    BorderThickness = new Thickness(1.5),
                    Child = CreateIcon("M7,12.5 L10.5,16 L17,8.5", Muted, 24),
                },
            };
            DockPanel.SetDock(tick, Dock.Right);
            row.Children.Add(tick);
        }

        if (GetIcon?.Invoke(step) is { } picture)
        {
            var icon = new Image { Source = picture, Width = IconSize, Height = IconSize, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(icon, BitmapInterpolationMode.HighQuality);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
        }

        row.Children.Add(texts);
        return new Border
        {
            Background = Row,
            BorderBrush = GetColor(step),
            BorderThickness = new Thickness(4, 0, 0, 0),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6, 2, 6),
            MinHeight = 46,
            Opacity = step.Urgency == StepUrgency.Later ? 0.75 : 1,
            Child = row,
            Tag = () => Opened?.Invoke(step),
        };
    }

    private static StackPanel CreateSpirit(SpiritAdvice spirit)
    {
        var total = Math.Max(1, Math.Max(spirit.Available, spirit.NeededNow));
        var isShort = spirit.Missing > 0;
        const double width = PanelWidth - 28;
        return new StackPanel
        {
            Margin = new Thickness(8, 2, 8, 4),
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = $"Spirit {spirit.NeededNow} of {spirit.Available}{(isShort ? $", {spirit.Missing} too little" : string.Empty)}", Foreground = isShort ? Warning : Muted, FontSize = 12.5 },
                new Border
                {
                    Background = Line,
                    CornerRadius = new CornerRadius(3),
                    Height = 6,
                    Child = new Border
                    {
                        Background = isShort ? Warning : Spirit,
                        CornerRadius = new CornerRadius(3),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = width * Math.Min(1, (double)spirit.NeededNow / total),
                    },
                },
            },
        };
    }

    private static Viewbox CreateIcon(string data, IBrush color, double size) => new()
    {
        Width = size,
        Height = size,
        Child = new Canvas
        {
            Width = 24,
            Height = 24,
            Children =
            {
                new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(data), Stroke = color, StrokeThickness = 2.2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round },
            },
        },
    };

    /// <summary>
    /// The same colors as on the build page.
    /// </summary>
    private static IBrush GetColor(NextStep step) => SolidColorBrush.Parse(step.Kind switch
    {
        StepKind.SkillGem or StepKind.GemUpgrade => "#0EA5E9",
        StepKind.SupportGem => "#06B6D4",
        StepKind.SpiritGem or StepKind.Spirit => "#8B5CF6",
        StepKind.Passive => "#F59E0B",
        StepKind.WeaponSetPassive => step.WeaponSet == 2 ? "#0D9488" : "#DC2626",
        StepKind.AscendancyPassive or StepKind.AscendancyTrial => "#EAB308",
        StepKind.CampaignReward => "#10B981",
        StepKind.Attributes => "#F43F5E",
        StepKind.Resistance => "#EF4444",
        StepKind.Stage => "#D946EF",
        StepKind.AreaLevel => "#84CC16",
        _ => "#A8A29E",
    });
}
