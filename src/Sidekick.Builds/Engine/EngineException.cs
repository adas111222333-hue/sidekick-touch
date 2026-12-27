namespace Sidekick.Builds.Engine;

/// <summary>
/// The engine works, but it could not answer.
/// </summary>
/// <param name="message">What it said.</param>
internal sealed class EngineException(string message) : Exception(message);
