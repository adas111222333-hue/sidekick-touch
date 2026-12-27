namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// Says how long ago something was, short enough for a small line.
/// </summary>
public static class AgeText
{
    /// <summary>
    /// Gets the text, e.g. "5 min ago".
    /// </summary>
    /// <param name="time">The time.</param>
    public static string Get(DateTimeOffset time) => (DateTimeOffset.Now - time) switch
    {
        { TotalMinutes: < 1 } => "just now",
        { TotalMinutes: < 60 } age => $"{age.TotalMinutes:0} min ago",
        { TotalHours: < 24 } age => $"{Math.Floor(age.TotalHours):0} h ago",
        { TotalDays: < 2 } => "yesterday",
        var age => $"{Math.Floor(age.TotalDays):0} days ago",
    };
}
