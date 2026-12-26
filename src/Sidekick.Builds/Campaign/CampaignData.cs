using System.Text.Json.Serialization;
using Sidekick.Builds.Data;

namespace Sidekick.Builds.Campaign;

/// <summary>
/// The campaign data from the files inside the library.
/// </summary>
internal sealed class CampaignData : ICampaignData
{
    private readonly Lazy<CampaignFile> campaign = new(() => GameDataFile.Read<CampaignFile>("campaign.json"));

    private readonly Lazy<IReadOnlyDictionary<string, CampaignArea>> areas = new(ReadAreas);

    /// <inheritdoc/>
    public string GameVersion => campaign.Value.GameVersion;

    /// <inheritdoc/>
    public IReadOnlyList<CampaignReward> Rewards => campaign.Value.Rewards;

    /// <inheritdoc/>
    public IReadOnlyList<AscendancyTrial> Trials => campaign.Value.Trials;

    /// <inheritdoc/>
    public IReadOnlyList<ResistancePenalty> ResistancePenalties => campaign.Value.ResistancePenalties;

    /// <inheritdoc/>
    public IReadOnlyList<CampaignAct> Acts => campaign.Value.Acts;

    /// <inheritdoc/>
    public IReadOnlyList<CampaignArea> Areas => areas.Value.Values.ToList();

    /// <inheritdoc/>
    public CampaignArea? FindArea(string? areaId) => string.IsNullOrEmpty(areaId) ? null : areas.Value.GetValueOrDefault(areaId);

    /// <inheritdoc/>
    public CampaignArea? FindAreaByName(string? name)
    {
        var key = NameKey.Of(name);
        if (key.Length == 0) return null;

        // Guides leave out "The" now and then.
        return areas.Value.Values.FirstOrDefault(x => NameKey.Of(x.Name) == key) ?? areas.Value.Values.FirstOrDefault(x => WithoutArticle(NameKey.Of(x.Name)) == WithoutArticle(key));

        static string WithoutArticle(string text) => text.StartsWith("the", StringComparison.Ordinal) ? text[3..] : text;
    }

    /// <inheritdoc/>
    public CampaignReward? FindReward(string? rewardId) => rewardId == null ? null : Rewards.FirstOrDefault(x => x.Id == rewardId);

    private static IReadOnlyDictionary<string, CampaignArea> ReadAreas()
    {
        var result = new Dictionary<string, CampaignArea>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in GameDataFile.Read<AreaFile>("areas.json").Areas)
        {
            result.TryAdd(row.Id, new CampaignArea(row.Id, row.Name, row.Act, row.Level, row.IsTown));
        }

        return result;
    }

    private sealed record CampaignFile(string GameVersion, IReadOnlyList<CampaignAct> Acts, IReadOnlyList<ResistancePenalty> ResistancePenalties, IReadOnlyList<AscendancyTrial> Trials, IReadOnlyList<CampaignReward> Rewards);

    private sealed record AreaFile(IReadOnlyList<AreaRow> Areas);

    private sealed record AreaRow
    {
        [JsonPropertyName("i")]
        public string Id { get; init; } = "";

        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("a")]
        public int Act { get; init; }

        [JsonPropertyName("l")]
        public int Level { get; init; }

        [JsonPropertyName("t")]
        public bool IsTown { get; init; }
    }
}
