using System.Text.Json;

namespace Sidekick.Builds.Storage;

/// <summary>
/// Reads and writes a JSON file so that a crash or an empty battery can't leave half a file behind.
/// </summary>
internal static class JsonFile
{
    /// <summary>
    /// Reads a file, or returns null when it isn't there or can't be read. A file that can't be read is kept as "*.bad", so nothing is lost for good
    /// when the app writes a new one.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <typeparam name="T">The type.</typeparam>
    public static async Task<T?> ReadAsync<T>(string path)
        where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;

            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(stream, BuildJson.Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            SetAside(path);
            return null;
        }
    }

    /// <summary>Writes a file: first next to it, then over it in one step.</summary>
    /// <param name="path">The file.</param>
    /// <param name="value">The content.</param>
    /// <typeparam name="T">The type.</typeparam>
    public static async Task WriteAsync<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".new";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, value, BuildJson.Options);
        }

        File.Move(temporary, path, overwrite: true);
    }

    private static void SetAside(string path)
    {
        try
        {
            File.Move(path, path + ".bad", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It can't even be renamed. Go on without it, the app must start.
        }
    }

    /// <summary>A name that is safe for a file on every system.</summary>
    /// <param name="name">The wanted name.</param>
    public static string SafeName(string name)
    {
        var result = new string(name.Select(x => x < ' ' || "<>:\"/\\|?*".Contains(x) ? ' ' : x).ToArray());
        result = string.Join(' ', result.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
        return result.Length == 0 ? "build" : result;
    }
}
