using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Apis.Poe.Trade.Clients.Models;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Models;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
namespace Sidekick.Apis.Poe.Trade;

public class ItemTradeService
(
    ILogger<ItemTradeService> logger,
    ICurrentGameLanguage currentGameLanguage,
    IHttpClientFactory httpClientFactory,
    LeagueProvider leagueProvider
) : IItemTradeService
{
    private static JsonSerializerOptions JsonSerializerOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        }
    };

    public Task<TradeSearchResult> Search(Item item, List<TradeFilter>? filters = null)
    {
        var query = GetQueryFromDefinition(item.TradeItem);

        foreach (var filter in filters ?? [])
        {
            filter.PrepareTradeRequest(query, item);
        }

        return Search(query, item.Game);

        Query GetQueryFromDefinition(TradeItem? tradeItem)
        {
            var query = new Query();

            if (!string.IsNullOrEmpty(tradeItem?.Discriminator))
            {
                query.Type = new TypeDiscriminator()
                {
                    Option = tradeItem.Type,
                    Discriminator = tradeItem.Discriminator,
                };
            }
            else
            {
                query.Type = tradeItem?.Type;
            }

            if (tradeItem?.Category == "monster" && !string.IsNullOrEmpty(tradeItem.Name))
            {
                query.Term = tradeItem.Name;
                query.Type = null;
            }
            else if (!string.IsNullOrEmpty(tradeItem?.Name))
            {
                query.Name = tradeItem.Name;
            }

            return query;
        }
    }

    public async Task<TradeSearchResult> Search(Query query, GameType game, Dictionary<string, string>? sort = null, CancellationToken cancellationToken = default)
    {
        try
        {
            logger.LogInformation("[Trade API] Querying Trade API.");

            var uri = new Uri($"{currentGameLanguage.Language.GetTradeApiBaseUrl(game)}search/{leagueProvider.Current.Id}");

            var json = GetJson(query, sort);

            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.PostAsync(uri, body, cancellationToken);

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<TradeSearchResult?>(content, JsonSerializerOptions);
            if (result != null) return result;
        }
        catch (SidekickException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Trade API] Exception thrown while querying trade api.");
        }

        throw new ApiErrorException();
    }

    /// <summary>
    /// The pages of the trade site for Path of Exile 2 have the game in front of the league, its API doesn't.
    /// </summary>
    private static string GetRealm(GameType game) => game == GameType.Poe2 ? "poe2/" : string.Empty;

    private static string GetJson(Query query, Dictionary<string, string>? sort)
    {
        var request = new QueryRequest()
        {
            Query = query,
        };
        if (sort != null)
        {
            request.Sort.Clear();
            foreach (var (key, direction) in sort) request.Sort.Add(key, direction);
        }

        return JsonSerializer.Serialize(request, JsonSerializerOptions);
    }

    public Uri GetSearchUri(Query query, GameType game, Dictionary<string, string>? sort = null)
    {
        return new Uri($"{currentGameLanguage.Language.GetTradeBaseUrl(game)}search/{GetRealm(game)}{leagueProvider.Current.Id}?q={Uri.EscapeDataString(GetJson(query, sort))}");
    }

    public async Task<List<TradeResult>> GetResults(GameType game, string queryId, List<string> ids, CancellationToken cancellationToken = default)
    {
        try
        {
            logger.LogInformation($"[Trade API] Fetching Trade API Listings from Query {queryId}.");

            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.GetAsync(currentGameLanguage.Language.GetTradeApiBaseUrl(game) + "fetch/" + string.Join(",", ids) + "?query=" + queryId, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<FetchResult<TradeResult?>>(content, JsonSerializerOptions);
            if (result == null)
            {
                return [];
            }

            return result.Result.Where(x => x != null).ToList()!;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, $"[Trade API] Exception thrown when fetching trade API listings from Query {queryId}.");
            throw new SidekickException("Sidekick could not fetch the listings from the trade API.");
        }
    }

    public async Task<Uri> GetTradeUri(GameType game, string queryId)
    {
        var baseUri = new Uri(currentGameLanguage.Language.GetTradeBaseUrl(game) + "search/");
        return new Uri(baseUri, $"{GetRealm(game)}{leagueProvider.Current.Id}/{queryId}");
    }
}
