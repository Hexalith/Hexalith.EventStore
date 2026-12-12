namespace Hexalith.EventStore.Operations.Models;

/// <summary>
/// Requests open backlog summary counts from the drain actor.
/// </summary>
/// <param name="TenantId">The tenant scope, or null for the trusted admin-wide view.</param>
public sealed record DeadLetterCountRequest(string? TenantId);
