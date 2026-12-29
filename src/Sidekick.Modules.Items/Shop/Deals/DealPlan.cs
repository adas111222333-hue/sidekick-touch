namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Decides what to look at next. The trade site only allows a few searches, so they go where the most deals can be.
/// </summary>
/// <param name="clock">The clock.</param>
internal sealed class DealPlan(TimeProvider clock)
{
    /// <summary>
    /// How long it takes until everything on sale is worth another look, when new offers are watched meanwhile.
    /// </summary>
    private static readonly TimeSpan StockAge = TimeSpan.FromHours(8);

    /// <summary>
    /// The same for what has no search for new offers of its own.
    /// </summary>
    private static readonly TimeSpan GoodsAge = TimeSpan.FromHours(1);

    /// <summary>
    /// Before that, there is hardly anything new.
    /// </summary>
    private static readonly TimeSpan NewAge = TimeSpan.FromMinutes(4);

    /// <summary>
    /// A mistake is gone after about this time, so waiting longer doesn't bring more of them.
    /// </summary>
    private static readonly TimeSpan MistakeAge = TimeSpan.FromMinutes(45);

    /// <summary>
    /// A deal that was seen this long ago may be sold.
    /// </summary>
    private static readonly TimeSpan CheckAge = TimeSpan.FromMinutes(25);

    /// <summary>
    /// How many of the best deals are looked at again.
    /// </summary>
    private const int MostChecked = 6;

    /// <summary>
    /// After how many steps one of them is looked at again.
    /// </summary>
    private const int CheckEvery = 14;

    /// <summary>
    /// How many deals an hour of new offers brings before anything is known, and how many hours it takes to believe something else.
    /// </summary>
    private const double UsualGain = 0.3;

    private const double GainTrust = 1.5;

    private static readonly DealMark Unknown = new();

    private int turn;

    /// <summary>
    /// Chooses the next step.
    /// </summary>
    /// <param name="hunts">Everything that can be looked for.</param>
    /// <param name="marks">What is known about them.</param>
    /// <param name="deals">The deals the player sees, the best first.</param>
    /// <returns>Null when everything was looked at just now.</returns>
    public DealStep? Next(IReadOnlyList<DealHunt> hunts, IReadOnlyDictionary<string, DealMark> marks, IReadOnlyList<Deal> deals)
    {
        turn++;
        var now = clock.GetUtcNow();
        if (turn % CheckEvery == 0 && deals.Where(x => !x.IsGone).Take(MostChecked).Where(x => now - x.Item.SeenAt > CheckAge).MinBy(x => x.Item.SeenAt) is { } deal)
        {
            return new DealStep($"whether {deal.Item.Item.Name} is still there", null, deal);
        }

        var stock = GetStock();
        var news = GetNews();
        var hunt = turn % 3 == 0 ? stock ?? news : news ?? stock;
        return hunt == null ? null : new DealStep(hunt.IsNew ? $"new {hunt.Title}" : hunt.Title, hunt, null);

        DealHunt? GetStock()
        {
            // From each kind something in turn, and those before that sell the best.
            var open = hunts.Where(x => !x.IsNew && GetAge(x) > (x.Kind == DealKind.Goods ? GoodsAge : StockAge)).GroupBy(x => x.Kind).ToList();
            var last = hunts.GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => x.Max(y => Get(y).LookedAt) ?? DateTimeOffset.MinValue);
            return open.OrderBy(x => last[x.Key]).ThenBy(x => x.Key).Select(kind => kind
                .GroupBy(x => x.ItemClass)
                .SelectMany(x => x.OrderBy(y => Get(y).LookedAt ?? DateTimeOffset.MinValue).Select((y, i) => (Hunt: y, Turn: i + x.Count(z => Get(z).LookedAt is { } at && now - at <= StockAge))))
                .OrderBy(x => Get(x.Hunt).LookedAt ?? DateTimeOffset.MinValue)
                .ThenBy(x => x.Turn)
                .First().Hunt).FirstOrDefault();
        }

        DealHunt? GetNews()
        {
            // Without knowing prices, new offers say nothing.
            var learned = hunts.Where(x => x.Use != null && Get(x).LookedAt != null).Select(x => x.ItemClass).ToHashSet();
            var open = hunts.Where(x => x.IsNew && (x.Category != null || learned.Contains(x.ItemClass))).ToList();
            var usual = open.GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => (x.Sum(y => Get(y).Gain) + (UsualGain * GainTrust)) / (x.Sum(y => Get(y).Hours) + GainTrust));
            return open
                .Where(x => GetAge(x) > NewAge)
                .MaxBy(x => (Get(x).Gain + (usual[x.Kind] * GainTrust)) / (Get(x).Hours + GainTrust) * Math.Min(GetAge(x).TotalHours, MistakeAge.TotalHours));
        }

        TimeSpan GetAge(DealHunt x) => now - (Get(x).LookedAt ?? DateTimeOffset.MinValue);

        DealMark Get(DealHunt x) => marks.GetValueOrDefault(x.Id) ?? Unknown;
    }
}
