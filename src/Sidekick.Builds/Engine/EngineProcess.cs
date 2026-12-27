using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Sidekick.Builds.Engine;

/// <summary>
/// The running engine. It gets a question as one line of JSON and answers with one, see engine.lua.
/// </summary>
internal sealed class EngineProcess : IDisposable
{
    /// <summary>
    /// Loading a big character takes a few seconds on a slow computer. Much more than that means it hangs.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(45);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Process process;

    private readonly ILogger logger;

    private readonly Queue<string> lastErrors = new();

    private int lastId;

    private EngineProcess(Process process, ILogger logger)
    {
        this.process = process;
        this.logger = logger;
        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;

            lock (lastErrors)
            {
                lastErrors.Enqueue(e.Data);
                if (lastErrors.Count > 15) lastErrors.Dequeue();
            }
        };
        process.BeginErrorReadLine();
    }

    /// <summary>
    /// Whether it can still be asked.
    /// </summary>
    public bool IsRunning => !process.HasExited;

    /// <summary>
    /// Starts the engine and waits until it is ready.
    /// </summary>
    /// <param name="files">Where it is.</param>
    /// <param name="logger">The logger.</param>
    public static async Task<EngineProcess> StartAsync(EngineFiles files, ILogger logger)
    {
        var start = new ProcessStartInfo
        {
            FileName = files.Program,
            WorkingDirectory = files.Source,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(files.Script);
        start.Environment["LUA_PATH"] = files.LuaPath;

        // The libraries of the package are for the browser in it.
        start.Environment.Remove("LD_LIBRARY_PATH");
        start.Environment.Remove("LD_PRELOAD");

        var stopwatch = Stopwatch.StartNew();
        var engine = new EngineProcess(Process.Start(start) ?? throw new InvalidOperationException("The engine did not start."), logger);
        try
        {
            // The game is more important.
            engine.process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            // It works like any other program then.
        }

        try
        {
            await engine.ReadAsync<EngineAnswer>(0);
        }
        catch
        {
            engine.Dispose();
            throw;
        }

        logger.LogInformation("[Engine] Ready after {Time} ms.", stopwatch.ElapsedMilliseconds);
        return engine;
    }

    /// <summary>
    /// Asks something. Only one question at a time.
    /// </summary>
    /// <param name="action">The name of the question.</param>
    /// <param name="content">What belongs to it.</param>
    /// <typeparam name="T">The kind of answer.</typeparam>
    public async Task<T> AskAsync<T>(string action, Dictionary<string, object?> content)
        where T : EngineAnswer
    {
        var id = ++lastId;
        content["id"] = id;
        content["do"] = action;
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(content, Json));
        await process.StandardInput.FlushAsync();
        return await ReadAsync<T>(id);
    }

    private async Task<T> ReadAsync<T>(int id)
        where T : EngineAnswer
    {
        using var timeout = new CancellationTokenSource(Patience);
        while (true)
        {
            string? line;
            try
            {
                line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"No answer after {Patience.TotalSeconds:0} seconds. {GetLastErrors()}");
            }

            if (line == null) throw new IOException($"The engine ended. {GetLastErrors()}");
            if (!line.StartsWith('{')) continue;

            var answer = JsonSerializer.Deserialize<T>(line, Json);
            if (answer == null || answer.Id != id) continue;
            if (answer.Error != null) throw new EngineException(answer.Error);
            return answer;
        }
    }

    private string GetLastErrors()
    {
        lock (lastErrors)
        {
            return string.Join(" | ", lastErrors);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            if (!process.HasExited) process.Kill();
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            logger.LogDebug(e, "[Engine] It was already gone.");
        }

        process.Dispose();
    }
}
