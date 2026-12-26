namespace Sidekick.Builds.Data;

/// <summary>
/// An ascendancy of a class.
/// </summary>
/// <param name="Id">The id used in .build files, e.g. "Witch3".</param>
/// <param name="Name">The name, e.g. "Lich".</param>
/// <param name="ClassName">The class it belongs to.</param>
/// <param name="StartNodeId">The passive where it starts, 0 when unknown.</param>
public sealed record AscendancyInfo(string Id, string Name, string ClassName, int StartNodeId);
