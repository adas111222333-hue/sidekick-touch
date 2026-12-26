using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Sidekick.Builds;
using Sidekick.Builds.Advice;

namespace Sidekick.Modules.Builds;

/// <summary>
/// A component that shows something about the followed build, and draws itself again when that changes.
/// </summary>
public abstract class BuildComponent : ComponentBase, IDisposable
{
    /// <summary>
    /// Gets or sets the followed build and the played character.
    /// </summary>
    [Inject]
    protected IBuildSession Session { get; set; } = null!;

    [Inject]
    private ILogger<BuildComponent> Logger { get; set; } = null!;

    /// <summary>
    /// Gets the current advice, or null when no build is followed.
    /// </summary>
    protected BuildAdvice? Advice => Session.Advice;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        Session.Changed += OnSessionChanged;
        await RunAsync(() => Session.StartAsync());
        await base.OnInitializedAsync();
    }

    /// <summary>
    /// Runs something that may fail, like saving a file, without taking the page down.
    /// </summary>
    protected async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            Logger.LogError(e, "[Builds] Something went wrong on the build page.");
        }
    }

    /// <summary>
    /// Called when the build or the character changed, before the component is drawn again.
    /// </summary>
    protected virtual void OnChanged()
    {
    }

    private void OnSessionChanged(object? sender, EventArgs e) => InvokeAsync(() =>
    {
        OnChanged();
        StateHasChanged();
    });

    /// <inheritdoc/>
    public virtual void Dispose()
    {
        Session.Changed -= OnSessionChanged;
        GC.SuppressFinalize(this);
    }
}
