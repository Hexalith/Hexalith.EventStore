namespace Hexalith.EventStore.DomainService;

/// <summary>Required coverage and bounded continuation for restoring a process index.</summary>
/// <param name="RequiredPage">Highest missing page known to be required by publication history.</param>
/// <param name="NextPage">Next page in a contiguous root scan.</param>
internal sealed record ProcessPublicationRecheck(int RequiredPage, int NextPage)
{
    /// <summary>Returns a conservative coverage bound when an older writer recorded only a probe cursor.</summary>
    internal static int LegacyRequiredPage(int probe)
        => probe == ProcessStateKeys.IndexPageLimit - 1 ? probe : Math.Max(0, probe - 1);
}
