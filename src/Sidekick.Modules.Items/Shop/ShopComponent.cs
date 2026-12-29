using Microsoft.AspNetCore.Components;
using Sidekick.Modules.Builds;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// A part of the shop. It knows the prices of the currencies, and stops everything it waits for when the page closes.
/// </summary>
public abstract class ShopComponent : BuildComponent
{
    private readonly CancellationTokenSource closing = new();

    private (decimal?, string) money;

    /// <summary>
    /// Creates the component.
    /// </summary>
    protected ShopComponent()
    {
        Closed = closing.Token;
    }

    /// <summary>
    /// Gets or sets the usual prices.
    /// </summary>
    [Inject]
    protected MarketPrices Market { get; set; } = null!;

    /// <summary>
    /// Gets or sets what the shop remembers.
    /// </summary>
    [Inject]
    protected ShopBook Book { get; set; } = null!;

    /// <summary>
    /// Gets or sets where the player was in the shop.
    /// </summary>
    [Inject]
    protected ShopPlace Place { get; set; } = null!;

    /// <summary>
    /// Gets or sets the way to other pages.
    /// </summary>
    [Inject]
    protected NavigationManager Navigation { get; set; } = null!;

    /// <summary>
    /// Gets what the currencies are worth.
    /// </summary>
    protected ShopRates Rates { get; private set; } = ShopRates.Unknown;

    /// <summary>
    /// Gets a value indicating whether the game is one the shop knows.
    /// </summary>
    protected bool IsSupported { get; private set; } = true;

    /// <summary>
    /// Ends when the page is closed.
    /// </summary>
    protected CancellationToken Closed { get; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        // The page can be closed again before the build was loaded.
        if (Closed.IsCancellationRequested) return;

        money = (Book.Current.Money, Book.Current.MoneyCurrency);
        Book.Changed += OnBookChanged;
        await LoadAsync(async () =>
        {
            IsSupported = await Market.IsSupportedAsync();
            if (IsSupported) Rates = await Market.GetRatesAsync(Closed) with { Shown = Book.Current.ShownCurrency };
        });
    }

    /// <summary>
    /// Loads something. A failure only means that it is missing, and closing the page stops it.
    /// </summary>
    /// <param name="action">What to load.</param>
    protected Task LoadAsync(Func<Task> action) => RunAsync(async () =>
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            // Nobody waits for it any more.
        }
    });

    /// <summary>
    /// Draws the component again after something changed outside of it.
    /// </summary>
    protected void Refresh() => _ = InvokeAsync(StateHasChanged);

    /// <summary>
    /// Called when the player can spend another amount of money, before the component is drawn again.
    /// </summary>
    protected virtual void OnMoneyChanged()
    {
    }

    private void OnBookChanged() => _ = InvokeAsync(() =>
    {
        Rates = Rates with { Shown = Book.Current.ShownCurrency };
        var next = (Book.Current.Money, Book.Current.MoneyCurrency);
        if (next != money)
        {
            money = next;
            OnMoneyChanged();
        }

        StateHasChanged();
    });

    /// <inheritdoc/>
    public override void Dispose()
    {
        Book.Changed -= OnBookChanged;
        closing.Cancel();
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
