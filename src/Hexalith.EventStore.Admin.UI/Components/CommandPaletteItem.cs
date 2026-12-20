namespace Hexalith.EventStore.Admin.UI.Components;

/// <summary>A searchable navigation entry in the Admin command palette.</summary>
/// <param name="Category">The grouping label.</param>
/// <param name="Label">The displayed action.</param>
/// <param name="Href">The local navigation target.</param>
public sealed record CommandPaletteItem(string Category, string Label, string Href)
{
    /// <summary>Gets whether only administrators may discover this entry.</summary>
    public bool AdminOnly { get; init; }
}
