using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.DomainService;

internal sealed class DomainServiceGatewayBoundCommandProofSource(
    string caller, string privateKey, IReadOnlySet<string> domains, TimeProvider timeProvider) : IEventStoreGatewayBoundCommandProofSource
{
    public ValueTask<string?> IssueAsync(BoundWorkloadCommandRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        return ValueTask.FromResult<string?>(domains.Contains(request.Command.Domain)
            ? BoundWorkloadCommandProof.Issue(request, caller, privateKey, timeProvider.GetUtcNow()) : null);
    }

    public ValueTask<string?> IssueStatusLookupAsync(string tenant, string messageId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<string?>(
            domains.Count > 0
            && TenantCanonicalizer.TryCanonicalize(tenant, out string canonicalTenant)
            && MessageIdGrammar.IsValid(messageId, version: 1)
                ? BoundWorkloadCommandProof.IssueStatusLookup(canonicalTenant, messageId, caller, privateKey, timeProvider.GetUtcNow())
                : null);
    }
}
