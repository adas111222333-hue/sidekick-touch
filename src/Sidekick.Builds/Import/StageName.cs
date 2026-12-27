using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// What the name of a stage says about when it is for. Authors write "Act 1", "Acts 2-3", "Level 1 - 40", "Lvl 44+", "Early maps" or "Endgame (mirror tier)".
/// </summary>
/// <param name="MinLevel">First level, when the name has one.</param>
/// <param name="MaxLevel">Last level, when the name has one.</param>
/// <param name="MinAct">First act, when the name has one.</param>
/// <param name="MaxAct">Last act, when the name has one.</param>
/// <param name="Kind">The part of the game.</param>
/// <param name="Rank">A usual level for names without numbers, to sort them. Null when the name says nothing.</param>
internal sealed partial record StageName(int? MinLevel, int? MaxLevel, int? MinAct, int? MaxAct, StageKind Kind, int? Rank)
{
    /// <summary>
    /// True for names such as "Overkill" or "Expensive": more than anyone needs, for players who are rich already. No level says when that is, so
    /// such a stage is never chosen without the player.
    /// </summary>
    public bool IsLuxury { get; private init; }

    /// <summary>True when the stage can be what a character plays at the end, so that nothing has to come after it.</summary>
    public bool CoversEndgame => Kind != StageKind.Campaign || MaxLevel == 100 || MinLevel != null && MaxLevel == null;

    /// <summary>Words of the endgame with the level at which such a stage usually starts, the most special first.</summary>
    private static readonly (string Word, int Level, StageKind Kind)[] Words =
    [
        ("mirror", 95, StageKind.Endgame),
        ("min-max", 94, StageKind.Endgame),
        ("minmax", 94, StageKind.Endgame),
        ("bis", 93, StageKind.Endgame),
        ("best in slot", 93, StageKind.Endgame),
        ("uber", 92, StageKind.Endgame),
        ("pinnacle", 90, StageKind.Endgame),
        ("late", 88, StageKind.Endgame),
        ("high", 88, StageKind.Endgame),
        ("final", 88, StageKind.Endgame),
        ("ultimate", 88, StageKind.Endgame),
        ("mid", 80, StageKind.Endgame),
        ("medium", 80, StageKind.Endgame),
        ("early map", 65, StageKind.EarlyEndgame),
        ("early end", 65, StageKind.EarlyEndgame),
        ("early-end", 65, StageKind.EarlyEndgame),
        ("budget", 65, StageKind.EarlyEndgame),
        ("starter", 65, StageKind.EarlyEndgame),
        ("starting", 65, StageKind.EarlyEndgame),
        ("entry", 65, StageKind.EarlyEndgame),
        ("transition", 65, StageKind.EarlyEndgame),
        ("early", 65, StageKind.EarlyEndgame),
        ("interlude", 60, StageKind.Campaign),
        ("start here", 1, StageKind.Campaign),
        ("leveling", 1, StageKind.Campaign),
        ("levelling", 1, StageKind.Campaign),
        ("campaign", 1, StageKind.Campaign),
        ("endgame", 75, StageKind.Endgame),
        ("end game", 75, StageKind.Endgame),
        ("end-game", 75, StageKind.Endgame),
        ("maps", 68, StageKind.EarlyEndgame),
        ("mapping", 68, StageKind.EarlyEndgame),
        ("tier 1", 65, StageKind.EarlyEndgame),
        ("t15", 80, StageKind.Endgame),
    ];

    /// <summary>Reads a name.</summary>
    /// <param name="name">The name of the stage.</param>
    public static StageName Parse(string? name)
    {
        var text = (name ?? "").ToLowerInvariant().Replace('–', '-').Replace('—', '-');
        var result = ParseText(text);
        return result with
        {
            // "Leveling (optional)" is still for a new character.
            IsLuxury = result.Kind != StageKind.Campaign && LuxuryExpression().IsMatch(text),
        };
    }

    private static StageName ParseText(string text)
    {
        var act = ActExpression().Match(text);
        if (act.Success && ToAct(act.Groups[1].Value) is { } firstAct)
        {
            var lastAct = act.Groups[2].Success ? ToAct(act.Groups[2].Value) ?? firstAct : firstAct;

            // "Act 4+" and "Act 6 - Endgame" go on after the campaign.
            var isOpen = act.Groups[3].Success;
            return new StageName(null, isOpen ? 100 : null, firstAct, isOpen ? 6 : Math.Max(firstAct, lastAct), StageKind.Campaign, null);
        }

        var range = RangeExpression().Match(text);
        if (range.Success && ToLevel(range.Groups[1].Value) is { } from && ToLevel(range.Groups[2].Value) is { } to && from <= to) return FromLevels(from, to);

        // "Level 44+", "70+", "lvl 90 and up"
        var open = OpenExpression().Match(text);
        if (open.Success && ToLevel(open.Groups[1].Value + open.Groups[2].Value) is { } start) return FromLevels(start, 100);

        // "Until level 30", "up to 45"
        var until = UntilExpression().Match(text);
        if (until.Success && ToLevel(until.Groups[1].Value) is { } end) return FromLevels(1, end);

        // "Level 30"
        var single = LevelExpression().Match(text);
        if (single.Success && ToLevel(single.Groups[1].Value) is { } level) return FromLevels(level, null);

        foreach (var (word, rank, kind) in Words)
        {
            if (text.Contains(word, StringComparison.Ordinal)) return new StageName(null, null, null, null, kind, rank);
        }

        return new StageName(null, null, null, null, StageKind.Unknown, null);
    }

    private static StageName FromLevels(int min, int? max) => new(min, max, null, null, min >= 80 ? StageKind.Endgame : min >= 64 ? StageKind.EarlyEndgame : StageKind.Campaign, null);

    private static int? ToLevel(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is >= 1 and <= 100 ? value : null;

    private static int? ToAct(string text) => text switch
    {
        "1" or "i" or "one" => 1,
        "2" or "ii" or "two" => 2,
        "3" or "iii" or "three" => 3,
        "4" or "iv" or "four" => 4,
        "5" or "v" or "five" => 5,
        "6" or "vi" or "six" => 6,
        _ => null,
    };

    [GeneratedRegex(@"\b(?:overkill|optional|expensive|luxur(?:y|ious)|aspirational|dream|giga|mirror|unlimited|for (?:the )?fun|no budget|big budget|high budget)\b")]
    private static partial Regex LuxuryExpression();

    [GeneratedRegex(@"\bacts?\s*(\d|iv|vi|i{1,3}|v|one|two|three|four|five|six)\b(?:\s*(?:-|to|/|&|and|,)\s*(?:act\s*)?(\d|iv|vi|i{1,3}|v|two|three|four|five|six)\b)?(\s*\+|\s*(?:-|to|&|and|\+)\s*(?:early\s*|late\s*)?(?:end\s?-?game|maps))?")]
    private static partial Regex ActExpression();

    // Not "0 - 2 ascendancy points" or "1-2 divines": without the word level, the second number has to look like a level.
    [GeneratedRegex(@"(?:\b(?:levels?|lvls?|lv\.?|l)\s*|^\D{0,3}|\()(\d{1,3})\s*(?:-|to|until|->|→)\s*(?:levels?|lvls?|lv\.?)?\s*(\d{1,3})\b(?!\s*(?:div|ex|point|passive))")]
    private static partial Regex RangeExpression();

    [GeneratedRegex(@"\b(?:levels?|lvls?|lv\.?)\s*(\d{1,3})\s*(?:\+|and up|onwards?|and above)|\b(\d{2,3})\s*\+(?!\s*%)")]
    private static partial Regex OpenExpression();

    [GeneratedRegex(@"\b(?:until|up to|to|till|before)\s*(?:levels?|lvls?|lv\.?)?\s*(\d{1,3})\b")]
    private static partial Regex UntilExpression();

    [GeneratedRegex(@"\b(?:levels?|lvls?|lv\.?)\s*(\d{1,3})\b")]
    private static partial Regex LevelExpression();
}
