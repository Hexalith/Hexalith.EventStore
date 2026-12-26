namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Identifies the aggregate stream targeted by a Durable Task step commit or lookup.</summary>
/// <param name="TenantId">The tenant identifier.</param>
/// <param name="Domain">The domain name.</param>
/// <param name="AggregateId">The aggregate identifier.</param>
public sealed record DurableTaskAggregateTarget(string TenantId, string Domain, string AggregateId)
{
    /// <summary>Validates that all target identity components are non-empty and within the 256-character bound.</summary>
    /// <exception cref="ArgumentException">Any identity component is null, whitespace, or exceeds 256 characters.</exception>
    internal void Validate()
    {
        if (!IsValidComponent(TenantId) || !IsValidComponent(Domain) || !IsValidComponent(AggregateId))
        {
            throw new ArgumentException(
                "Durable Task aggregate target values must be non-empty and at most 256 characters.",
                nameof(TenantId));
        }
    }

    private static bool IsValidComponent(string? value)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= 256;
}
