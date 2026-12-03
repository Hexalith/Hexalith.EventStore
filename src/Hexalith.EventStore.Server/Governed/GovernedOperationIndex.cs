namespace Hexalith.EventStore.Server.Governed;

/// <summary>A lifetime protected locator. On erasure it only prevents reuse and cannot disclose the original receipt.</summary>
internal sealed record GovernedOperationIndex(string Intent, string Stream, string Record);
