using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminDeadLetterApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminDeadLetterApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Without tenant scope, no count is available.</summary>
    public virtual Task<int?> GetDeadLetterCountAsync(CancellationToken ct = default)
        => Task.FromResult<int?>(null);

    /// <summary>Gets the authorized count for the selected tenant.</summary>
    public virtual async Task<int?> GetDeadLetterCountAsync(string tenantId, CancellationToken ct = default)
        => (await AdminUiAdapter.RequireAsync(_api.Client.Backlog.GetDeadLetterSummaryAsync(tenantId, ct), ct).ConfigureAwait(false)).Count;

    /// <summary>Delegates to the shared Recovery facet.</summary>
    public virtual Task<PagedResult<DeadLetterEntry>> GetDeadLettersAsync(
        string? tenantId = null,
        int count = 100,
        string? continuationToken = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Recovery.GetDeadLettersAsync(tenantId, count, continuationToken, ct), ct);

    /// <summary>Delegates to the shared Recovery facet.</summary>
    public virtual Task<AdminOperationResult?> RetryDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Recovery.RetryDeadLettersAsync(tenantId, messageIds, ct), ct, recovery: true);

    /// <summary>Delegates to the shared Recovery facet.</summary>
    public virtual Task<AdminOperationResult?> SkipDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Recovery.SkipDeadLettersAsync(tenantId, messageIds, ct), ct, recovery: true);

    /// <summary>Delegates to the shared Recovery facet.</summary>
    public virtual Task<AdminOperationResult?> ArchiveDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Recovery.ArchiveDeadLettersAsync(tenantId, messageIds, ct), ct, recovery: true);
}
