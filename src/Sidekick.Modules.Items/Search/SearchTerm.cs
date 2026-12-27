namespace Sidekick.Modules.Items.Search;

/// <summary>
/// A piece of an expression in two parts, so that pieces with the same start can share it.
/// </summary>
/// <param name="Start">The number and what is before it. Empty when there is no number.</param>
/// <param name="End">What comes after it.</param>
public readonly record struct SearchTerm(string Start, string End)
{
    /// <inheritdoc/>
    public override string ToString() => Start + End;
}
