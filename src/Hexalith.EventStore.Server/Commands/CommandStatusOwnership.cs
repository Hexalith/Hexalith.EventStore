using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>Server-issued ownership metadata for one restricted status poll. Contains no command payload.</summary>
/// <param name="Enrollment">Protected decision that admitted the command.</param>
/// <param name="Tenant">Storage tenant.</param>
/// <param name="MessageId">Accepted execution message identifier.</param>
/// <param name="Domain">Accepted domain.</param>
/// <param name="AggregateId">Accepted target.</param>
/// <param name="CommandType">Accepted command type.</param>
/// <param name="CorrelationId">Accepted execution correlation.</param>
/// <param name="ArchiveId">Unique immutable payload version. Never reuse across writes.</param>
/// <param name="ExpiresAt">Upper bound on ownership, independent of provider eviction.</param>
public sealed record CommandStatusOwnership(Guid Enrollment, string Tenant, string MessageId,
    string Domain, string AggregateId, string CommandType, string CorrelationId, DateTimeOffset ExpiresAt, Guid ArchiveId)
{
    /// <summary>Derives metadata only for an enrolled execution with an exact archive address.</summary>
    internal static CommandStatusOwnership? Create(ArchivedCommand command, string tenant, string messageId, DateTimeOffset expiry, Guid archiveId)
        => command.StatusEnrollment is { } id && id != Guid.Empty && command.Tenant == tenant
           && command.MessageId == messageId && !string.IsNullOrWhiteSpace(command.CorrelationId)
           && command.Payload is { Length: > 0 } && command.Extensions is null
            ? new(id, tenant, messageId, command.Domain, command.AggregateId, command.CommandType, command.CorrelationId, expiry, archiveId)
            : null;

    /// <summary>Checks the lookup result before the first full archive read.</summary>
    internal bool Authorizes(Guid enrollment, string tenant, string messageId)
        => ArchiveId != Guid.Empty && enrollment != Guid.Empty && Enrollment == enrollment && Tenant == tenant && MessageId == messageId
           && !string.IsNullOrWhiteSpace(Domain) && !string.IsNullOrWhiteSpace(AggregateId)
           && !string.IsNullOrWhiteSpace(CommandType) && CorrelationIdGrammar.IsValid(CorrelationId)
           && MessageIdGrammar.IsValid(MessageId, 1)
           && ExpiresAt > DateTimeOffset.UtcNow;
}
