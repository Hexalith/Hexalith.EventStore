namespace Hexalith.EventStore.Server.Governed;

/// <summary>The seeded, conditionally rewritten tenant fence and discoverable downstream work.</summary>
internal sealed record GovernedOwnerState(string InstallationId, string Fence, long Revision, string[] Pending);
