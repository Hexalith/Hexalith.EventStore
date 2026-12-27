using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Recovery operations.</summary>
public sealed class AdminRecoveryClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminRecoveryClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls DeadLetters.ListDeadLetters through the shared Admin transport.</summary>
    public Task<AdminResult<PagedResult<DeadLetterEntry>>> GetDeadLettersAsync(string? tenantId = null, int count = 100, string? continuationToken = null, CancellationToken ct = default)
        => _transport.SendAsync<PagedResult<DeadLetterEntry>>("dead-letters.list", ct,
            [("tenantId", tenantId), ("count", count), ("continuationToken", continuationToken)], valid: tenantId is not null);

    /// <summary>Calls DeadLetters.RetryDeadLetters through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> RetryDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.DeadLettersRetry, ct,
            [("tenantId", tenantId)],
            body: new { MessageIds = messageIds },
            valid: messageIds is { Count: > 0 and <= 1000 } && messageIds.All(id => AdminInput.Text(id)));

    /// <summary>Calls DeadLetters.SkipDeadLetters through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> SkipDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.DeadLettersSkip, ct,
            [("tenantId", tenantId)],
            body: new { MessageIds = messageIds },
            valid: messageIds is { Count: > 0 and <= 1000 } && messageIds.All(id => AdminInput.Text(id)));

    /// <summary>Calls DeadLetters.ArchiveDeadLetters through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ArchiveDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.DeadLettersArchive, ct,
            [("tenantId", tenantId)],
            body: new { MessageIds = messageIds },
            valid: messageIds is { Count: > 0 and <= 1000 } && messageIds.All(id => AdminInput.Text(id)));
}
