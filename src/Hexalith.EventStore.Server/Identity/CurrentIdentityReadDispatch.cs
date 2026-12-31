using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Security;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Server.Identity;

/// <summary>Development-only conditional dispatch on the existing query transport. Never cache or archive
/// this exchange. Source, custody and authority changes must be ordered under the same release fence.</summary>
public sealed class CurrentIdentityReadDispatch(IIdentityAdmissionProof verifier, TimeProvider clock, TimeSpan timeout)
{
    private const string Prefix = "Hexalith.Parties.Contracts.Queries.";

    /// <summary>Authorize before reading, qualify the exact observation and reconfirm at release.
    /// No ordinary mediator fallback or production registration.</summary>
    public async Task<SubmitQueryResponse> ExecuteAsync(byte[] request, string correlationId, Lock fence,
        Func<IdentityAdmissionScope, byte[], CancellationToken, Task<(IdentityAdmissionScope Scope, string Proof,
            Func<string, bool> Current, Func<byte[], CancellationToken, Task<string?>> Confirm)?>> admit,
        Func<AggregateIdentity, EventEnvelope[]> read, Func<AggregateIdentity, EventEnvelope[], bool> confirmed,
        Func<QueryEnvelope, IdentityAdmissionScope, EventEnvelope[], CancellationToken,
            Task<(byte[] Observation, Func<bool> Eligible)?>> select, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(admit);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(confirmed);
        ArgumentNullException.ThrowIfNull(select);
        token.ThrowIfCancellationRequested();
        SubmitQueryResponse Refuse(string outcome = "Unavailable")
            => new(correlationId, JsonSerializer.SerializeToElement(new { outcome }));
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromSeconds(30)) return Refuse();
        long timestamp = clock.GetTimestamp();
        var last = clock.GetUtcNow();
        try
        {
            using var budget = new AuthoritativeStreamReadDeadline(timeout, clock, token, timestamp);
            return await budget.ReadWithAdmissionAsync(DispatchAsync).ConfigureAwait(false);
        }
        catch (Exception)
        {
            token.ThrowIfCancellationRequested();
            return Refuse();
        }

        async Task<SubmitQueryResponse> DispatchAsync(CancellationToken work)
        {
            var deadline = last.Add(timeout);
            using var document = JsonDocument.Parse(request, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.EnumerateObject().Count() != 6 || root.GetProperty("domain").GetString() != "party"
                || root.GetProperty("queryType").GetString() is not string operation
                || operation is not (Prefix + "VerifyPartyCaller" or Prefix + "ResolvePredefinedApprover")) return Refuse("Denied");
            var target = new AggregateIdentity(root.GetProperty("tenant").GetString()!, "party", root.GetProperty("aggregateId").GetString()!);
            if (target.TenantId != root.GetProperty("tenant").GetString() || target.AggregateId != root.GetProperty("entityId").GetString())
                return Refuse("Denied");
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(root.GetProperty("payload"));
            var scope = new IdentityAdmissionScope(target.TenantId, target.Domain, target.AggregateId,
                operation, correlationId, correlationId, IdentityAdmissionProof.Digest(payload));
            var admission = await admit(scope, payload.ToArray(), work).ConfigureAwait(false);
            work.ThrowIfCancellationRequested();
            if (admission is not { } grant || grant.Scope != (scope with { LogicalId = grant.Scope.LogicalId })
                || !grant.Scope.LogicalId.StartsWith("current-read-v1.", StringComparison.Ordinal)) return Refuse("Denied");
            var initial = verifier.Verify(grant.Proof, grant.Scope);
            if (initial is null || initial.IssuedAt < last) return Refuse("Denied");
            last = initial.IssuedAt;
            if (initial.ExpiresAt < deadline) deadline = initial.ExpiresAt;
            var query = new QueryEnvelope(target.TenantId, target.Domain, target.AggregateId, operation, payload,
                correlationId, initial.SourceId, target.AggregateId) { IdentityAdmissionProof = grant.Proof };
            EventEnvelope[] source;
            byte[] prefix;
            lock (fence)
            {
                if (!Valid()) return Refuse("Denied");
                source = read(target);
                if (!confirmed(target, source) || !Valid()) return Refuse();
                prefix = JsonSerializer.SerializeToUtf8Bytes(source);
            }
            var selection = await select(query, grant.Scope, source, work).ConfigureAwait(false);
            if (selection is not { } chosen) return Refuse();
            byte[] observation = chosen.Observation.ToArray();
            var evidence = JsonSerializer.Deserialize<JsonElement>(observation);
            var observed = evidence.GetProperty("observedAt").GetDateTimeOffset();
            if (evidence.GetProperty("sourcePosition").GetInt64() != source.Length || observed < last
                || observed > clock.GetUtcNow()) return Refuse();
            lock (fence)
            {
                if (!Valid() || !Matches() || !chosen.Eligible()) return Refuse();
            }
            var challenge = scope with { LogicalId = IdentityAdmissionProof.Digest(Encoding.UTF8.GetBytes(grant.Proof)),
                PayloadDigest = IdentityAdmissionProof.Digest(observation) };
            string? signature = await grant.Confirm(observation.ToArray(), work).ConfigureAwait(false);
            lock (fence)
            {
                var approval = verifier.Verify(signature, challenge);
                if (approval is null || approval.SourceId != initial.SourceId || approval.IssuedAt < last
                    || approval.ExpiresAt > initial.ExpiresAt || approval.AuthorityRevision != initial.AuthorityRevision) return Refuse();
                if (approval.ExpiresAt < deadline) deadline = approval.ExpiresAt;
                last = approval.IssuedAt;
                if (evidence.TryGetProperty("humanBinding", out var human))
                {
                    if (!approval.ActorActive || approval.TargetActorId != human.GetProperty("authenticatedHumanActorId").GetString()
                        || approval.ActorRevision != human.GetProperty("actorRevision").GetInt64()
                        || deadline > human.GetProperty("validUntil").GetDateTimeOffset()) return Refuse();
                }
                else if (approval.TargetActorId is not null || approval.ActorActive || approval.ActorRevision != 0) return Refuse();
                var result = new SubmitQueryResponse(correlationId, JsonSerializer.SerializeToElement(new { outcome = "Resolved", evidence }));
                return Valid() && Matches() && chosen.Eligible() && verifier.Verify(signature, challenge) == approval && Valid()
                    ? result : Refuse();
            }

            bool Matches()
            {
                var current = read(target);
                return confirmed(target, current) && prefix.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(current));
            }

            bool Valid()
            {
                work.ThrowIfCancellationRequested();
                if (verifier.Verify(grant.Proof, grant.Scope) != initial || !grant.Current(grant.Proof)) return false;
                DateTimeOffset now = clock.GetUtcNow();
                if (now < last || now >= deadline || clock.GetElapsedTime(timestamp) >= timeout) return false;
                last = now;
                return !work.IsCancellationRequested;
            }
        }
    }
}
