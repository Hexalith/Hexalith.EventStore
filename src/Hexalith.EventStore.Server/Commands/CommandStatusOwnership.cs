using System.Security.Cryptography;
using System.Text.Json;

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
    /// <summary>Version one binds both payload and status. Older payload-only receipts have zero.</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Opaque address shared only by the two rows for this exact admission.</summary>
    internal string Version => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new[] { Tenant, MessageId, Enrollment.ToString("N"), Domain, AggregateId, CommandType, CorrelationId, ArchiveId.ToString("N") })));

    /// <summary>Preserves the original message key for ordinary status and actor repairs.</summary>
    internal static string StatusAddress(string messageId, string? version)
        => version is null ? messageId : messageId + ":version:" + version;

    /// <summary>Matches status content as well as its storage address.</summary>
    internal bool Matches(CommandStatusRecord? status)
        => status is not null && status.MessageId == MessageId && status.CorrelationId == CorrelationId
           && status.Domain == Domain && status.AggregateId == AggregateId;

    /// <summary>Revalidates the receipt after a protected fetch.</summary>
    internal async Task<bool> IsCurrentAsync(ICommandArchiveStore archive, CancellationToken token)
        => this == await archive.ReadStatusOwnershipAsync(Tenant, MessageId, token).ConfigureAwait(false)
           && ExpiresAt > DateTimeOffset.UtcNow && !token.IsCancellationRequested;

    /// <inheritdoc/>
    public override string ToString() => nameof(CommandStatusOwnership);

    /// <summary>Derives metadata only for an enrolled execution with an exact archive address.</summary>
    internal static CommandStatusOwnership? Create(ArchivedCommand command, string tenant, string messageId, DateTimeOffset expiry, Guid archiveId)
        => command.StatusEnrollment is { } id && id != Guid.Empty && command.Tenant == tenant
           && command.MessageId == messageId && !string.IsNullOrWhiteSpace(command.CorrelationId)
           && command.Payload is { Length: > 0 } && command.Extensions is null
            ? new(id, tenant, messageId, command.Domain, command.AggregateId, command.CommandType, command.CorrelationId, expiry, archiveId) { SchemaVersion = 1 }
            : null;

    /// <summary>Checks the lookup result before the first full archive read.</summary>
    internal bool Authorizes(Guid enrollment, string tenant, string messageId)
        => SchemaVersion == 1 && ArchiveId != Guid.Empty && enrollment != Guid.Empty && Enrollment == enrollment && Tenant == tenant && MessageId == messageId
           && !string.IsNullOrWhiteSpace(Domain) && !string.IsNullOrWhiteSpace(AggregateId)
           && !string.IsNullOrWhiteSpace(CommandType) && CorrelationIdGrammar.IsValid(CorrelationId)
           && MessageIdGrammar.IsValid(MessageId, 1)
           && ExpiresAt > DateTimeOffset.UtcNow;
}
