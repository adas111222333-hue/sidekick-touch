namespace Sidekick.Builds.Guides;

/// <summary>
/// What a line of a text is.
/// </summary>
public enum GuideBlockKind
{
    /// <summary>Normal text.</summary>
    Paragraph,

    /// <summary>A heading.</summary>
    Heading,

    /// <summary>An entry of a list.</summary>
    Item,

    /// <summary>An entry of a list inside another one.</summary>
    SubItem,
}
