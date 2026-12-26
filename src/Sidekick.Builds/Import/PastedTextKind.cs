namespace Sidekick.Builds.Import;

/// <summary>
/// What a text the player pasted is.
/// </summary>
public enum PastedTextKind
{
    /// <summary>Nothing that can be used.</summary>
    Unknown,

    /// <summary>Nothing was pasted.</summary>
    Empty,

    /// <summary>A link to a Mobalytics build guide.</summary>
    MobalyticsGuideUrl,

    /// <summary>A link to the page of a character on Mobalytics.</summary>
    MobalyticsCharacterUrl,

    /// <summary>Another Mobalytics page, e.g. the list of builds. The in-app browser can open it.</summary>
    MobalyticsOtherUrl,

    /// <summary>The HTML or the data of a Mobalytics page.</summary>
    MobalyticsPage,

    /// <summary>A link to a Path of Building code (pobb.in, poe2db, pastebin and others).</summary>
    PathOfBuildingUrl,

    /// <summary>
    /// A link to poe.ninja. The site asks other apps not to read its characters and builds, but has a button that copies their code.
    /// </summary>
    NinjaUrl,

    /// <summary>A Path of Building 2 code.</summary>
    PathOfBuildingCode,

    /// <summary>The content of a .build file.</summary>
    BuildFile,

    /// <summary>The path of a file on this computer (.build, .zip, .txt, .html or .json).</summary>
    FilePath,

    /// <summary>An item copied from the game.</summary>
    Item,

    /// <summary>A link to a site that is not supported.</summary>
    UnsupportedUrl,

    /// <summary>Something of the first Path of Exile.</summary>
    PathOfExile1,
}
