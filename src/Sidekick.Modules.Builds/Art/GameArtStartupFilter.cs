using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Sidekick.Modules.Builds.Art;

/// <summary>
/// Answers the requests of the pages for pictures of the game, at <see cref="Address"/>. A filter adds itself, so the host of the
/// app doesn't have to know about it.
/// </summary>
internal sealed class GameArtStartupFilter : IStartupFilter
{
    /// <summary>
    /// Where the pictures are. The rest of the address is the name of the picture with ".webp".
    /// </summary>
    public const string Address = "/game-art";

    private const string FileType = ".webp";

    /// <inheritdoc/>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Map(Address, art => art.Run(AnswerAsync));
        next(app);
    };

    private static async Task AnswerAsync(HttpContext context)
    {
        var name = context.Request.Path.Value?.TrimStart('/') ?? string.Empty;
        var path = name.EndsWith(FileType, StringComparison.Ordinal)
            ? await context.RequestServices.GetRequiredService<GameArtCache>().GetAsync(name[..^FileType.Length])
            : null;
        if (path == null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "image/webp";
        context.Response.Headers.CacheControl = "public, max-age=604800";
        await context.Response.SendFileAsync(path);
    }
}
