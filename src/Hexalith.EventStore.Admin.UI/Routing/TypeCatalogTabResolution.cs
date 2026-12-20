namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Represents the normalized result of evaluating the <c>tab</c> query parameter on <c>/types</c>.
/// </summary>
/// <param name="ActiveTab">The canonical inner tab identifier selected for rendering.</param>
/// <param name="IsExplicitValid">Whether the URL explicitly supplied a permitted tab value.</param>
/// <param name="WasUnknownFallback">Whether an unrecognized tab value fell back to the catalog default.</param>
public sealed record TypeCatalogTabResolution(
    string ActiveTab,
    bool IsExplicitValid,
    bool WasUnknownFallback);
