using Sidekick.Game.Parser.Filters.Types;

namespace Sidekick.Game.Parser.QuickPrice;

/// <summary>
/// What a quick price check looks for. It starts with the best stats of an item and close numbers, and can ask for less when there are too few
/// items like that.
/// </summary>
public sealed class QuickPriceSelection
{
    /// <summary>
    /// How much of a number other items need at least. Nobody has exactly the same item.
    /// </summary>
    private const double FirstShare = 0.85;

    private const double LastShare = 0.7;

    /// <summary>
    /// With fewer stats than this, the items would have nothing in common with the checked one.
    /// </summary>
    private const int FewestPicks = 2;

    private readonly List<QuickPricePick> picks;

    private double share = FirstShare;

    /// <summary>
    /// Creates the selection and fills in the filters.
    /// </summary>
    /// <param name="picks">What to look for.</param>
    internal QuickPriceSelection(IEnumerable<QuickPricePick> picks)
    {
        this.picks = picks.OrderByDescending(x => x.Worth).ToList();
        Apply();
    }

    /// <summary>
    /// Gets what is looked for, the most important first.
    /// </summary>
    public IReadOnlyList<QuickPricePick> Picks => picks;

    /// <summary>
    /// Gets a value indicating whether the search was made easier, so the items found are less like the checked one.
    /// </summary>
    public bool IsLoose { get; private set; }

    /// <summary>
    /// Asks for less: without the least important stat, or with lower numbers when there are only a few stats.
    /// </summary>
    /// <returns>False when asking for even less makes no sense.</returns>
    public bool Loosen()
    {
        if (picks.Count > FewestPicks)
        {
            picks[^1].Filter.Checked = false;
            picks.RemoveAt(picks.Count - 1);
        }
        else if (share > LastShare)
        {
            share = LastShare;
        }
        else
        {
            return false;
        }

        IsLoose = true;
        Apply();
        return true;
    }

    private void Apply()
    {
        foreach (var pick in picks)
        {
            pick.Filter.Checked = true;
            SetMinimum(pick.Filter);
        }
    }

    private void SetMinimum(TradeFilter filter)
    {
        switch (filter)
        {
            case StatFilter { Stat.HasValues: true } stat:
                stat.Min = ((INormalizableFilter)stat).NormalizeMinValue(1 - share);
                stat.Max = null;
                break;
            case PseudoFilter pseudo:
                pseudo.Min = ((INormalizableFilter)pseudo).NormalizeMinValue(1 - share);
                pseudo.Max = null;
                break;
            case DoublePropertyFilter property:
                property.Min = Math.Floor(property.Value * share);
                property.Max = null;
                break;
            case IntPropertyFilter property:
                property.Min = (int)(property.Value * share);
                property.Max = null;
                break;
        }
    }
}
