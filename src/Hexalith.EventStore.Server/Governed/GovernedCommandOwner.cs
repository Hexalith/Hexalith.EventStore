using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Identity;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>The fresh, opt-in governed command owner. There is no ordinary-path fallback.</summary>
public sealed partial class GovernedCommandOwner
{
    internal const int MaximumRecordsPerStream = 128;
    internal const int MaximumPending = 512;
    private const int MaximumRecordBytes = 1_048_576;
    private const int MaximumStreamBytes = 8_388_608;
    private const string Anchor = "owner-fence";
    private readonly DaprGovernedCommandStore _store;
    private readonly IGovernedCommandAuthority _authority;
    private readonly IGovernedCommandContract[] _contracts;
    private readonly TimeProvider _clock;
    private readonly GovernedCommandDomains _domains;

    internal GovernedCommandOwner(DaprClient client, IGovernedCommandAuthority authority,
        IEnumerable<IGovernedCommandContract> contracts, TimeProvider clock, GovernedCommandDomains domains)
    {
        _store = new(client);
        _authority = authority;
        _contracts = [.. contracts];
        _clock = clock;
        _domains = domains;
    }

    internal async Task<GovernedCommandResponse> ExecuteAsync(GovernedCommandContext context, bool lookup,
        Func<bool> ingressIsCurrent, CancellationToken cancellationToken)
    {
        using var budget = CreateBudget(cancellationToken);
        CancellationToken token = budget.Token;
        byte[]? indexKey = null;
        byte[]? protectionKey = null;
        try
        {
            GovernedCommandRequest request = context.Request;
            if (!TryValidate(request, context.Origin, out AggregateIdentity? target) || !_domains.Contains(target!.Domain))
                return new(GovernedCommandStatus.Refused);
            IGovernedCommandContract[] matching = [.. _contracts.Where(contract => contract.Id == request.Contract
                && contract.Domain == target.Domain && contract.CommandType == request.Command.CommandType)];
            if (matching.Length != 1)
                return new(GovernedCommandStatus.Refused);
            var installation = await ResolveAsync(target.TenantId, token).ConfigureAwait(false);
            if (installation is null || !await AuthorizedAsync(installation, context,
                    lookup ? GovernedCommandPhase.Receipt : GovernedCommandPhase.Submit, ingressIsCurrent, token).ConfigureAwait(false))
                return new(GovernedCommandStatus.Refused);
            JsonElement input = matching[0].Normalize(request.Command.Payload);
            if (!BoundedObject(input, 262_144))
                return new(GovernedCommandStatus.Refused);
            indexKey = await _authority.RentIndexKeyAsync(installation, token).ConfigureAwait(false);
            protectionKey = await _authority.RentProtectionKeyAsync(installation, token).ConfigureAwait(false);
            if (indexKey.Length != 32 || protectionKey.Length != 32)
                return new(GovernedCommandStatus.Refused);
            string operation = OperationKey(installation, request, indexKey);
            string stream = StreamKey(installation, target, indexKey);
            string intent = GovernedRecordCodec.Index(indexKey, "intent", installation.Tenant, request.Contract,
                request.PrincipalType, request.PrincipalId, request.Command.CommandType, stream, request.ExpectedRevision,
                CanonicalInputDigest(input));
            GovernedStoreValue<GovernedOwnerState> anchor = await ReadAnchorAsync(installation, token).ConfigureAwait(false);
            if (anchor.Value is null)
                return new(GovernedCommandStatus.Refused);

            GovernedCommandResponse? prior = await ReadReceiptAsync(installation, context, operation, stream, intent,
                protectionKey, ingressIsCurrent, token).ConfigureAwait(false);
            if (prior is not null)
                return prior;
            if (lookup)
                return new(await AuthorizedAsync(installation, context, GovernedCommandPhase.Receipt, ingressIsCurrent, token)
                    .ConfigureAwait(false) ? GovernedCommandStatus.NotFound : GovernedCommandStatus.Refused);

            GovernedStoreValue<GovernedStreamState> tail = await _store.ReadAsync<GovernedStreamState>(installation, stream, token)
                .ConfigureAwait(false);
            if (tail.Value is { Erased: true } || (tail.Value?.DomainRevision ?? 0) != request.ExpectedRevision)
                return new(GovernedCommandStatus.Conflict);
            if ((tail.Value?.Records.Length ?? 0) >= MaximumRecordsPerStream || anchor.Value.Pending.Length >= MaximumPending)
                return new(GovernedCommandStatus.Refused);
            EventEnvelope[] committedStream = await ReadVerifiedStreamAsync(installation, target, tail.Value, protectionKey, token)
                .ConfigureAwait(false);
            GovernedCommandEffect? effect = await matching[0].EvaluateAsync(target, input.Clone(), request.ExpectedRevision,
                Array.AsReadOnly(committedStream), token).ConfigureAwait(false);
            if (effect is null || !ValidateEffect(effect, request.ExpectedRevision) || !matching[0].VerifyEffect(effect, request.ExpectedRevision))
                return new(GovernedCommandStatus.Refused);

            // The seeded tenant ETag is a real CAS on every command, including first stream/index writes.
            // No provider retry after the commit is attempted, including transport failure or cancellation.
            string recordAddress = "record/" + operation;
            var (record, nextTail) = BuildRecord(context, target, tail.Value, effect, recordAddress, operation, intent);
            byte[] sealedRecord = GovernedRecordCodec.Seal(record, protectionKey, installation, recordAddress);
            if (sealedRecord.Length > MaximumRecordBytes || (tail.Value?.SealedBytes ?? 0) + sealedRecord.Length > MaximumStreamBytes)
                return new(GovernedCommandStatus.Refused);
            nextTail = nextTail with { SealedBytes = (tail.Value?.SealedBytes ?? 0) + sealedRecord.Length };
            GovernedOwnerState nextAnchor = anchor.Value with
            {
                Revision = checked(anchor.Value.Revision + 1),
                Pending = [.. anchor.Value.Pending, recordAddress],
            };
            var operations = new[]
            {
                DaprGovernedCommandStore.Write(installation, Anchor, nextAnchor, anchor.ETag),
                DaprGovernedCommandStore.Write(installation, stream, nextTail, tail.ETag),
                DaprGovernedCommandStore.Write(installation, operation, new GovernedOperationIndex(intent, stream, recordAddress), null),
                DaprGovernedCommandStore.Write(installation, recordAddress, sealedRecord, null),
            };
            if (!await AuthorizedAsync(installation, context, GovernedCommandPhase.Commit, ingressIsCurrent, token).ConfigureAwait(false))
                return new(GovernedCommandStatus.Refused);
            token.ThrowIfCancellationRequested();

            try
            {
                await _store.CommitAsync(installation, operations, token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed acknowledgement is not proof of failure. Strong-read the exact receipt below.
            }

            var reconciled = await ReadReceiptAsync(installation, context, operation, stream, intent, protectionKey,
                ingressIsCurrent, token).ConfigureAwait(false);
            if (reconciled is not null)
                return reconciled;
            GovernedStoreValue<GovernedStreamState> latest = await _store.ReadAsync<GovernedStreamState>(installation, stream, token)
                .ConfigureAwait(false);
            return new(latest.ETag != tail.ETag ? GovernedCommandStatus.Conflict : GovernedCommandStatus.Unknown);
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException)
        {
            return new(GovernedCommandStatus.Refused);
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new(GovernedCommandStatus.Unknown);
        }
        finally
        {
            if (indexKey is not null)
                CryptographicOperations.ZeroMemory(indexKey);
            if (protectionKey is not null)
                CryptographicOperations.ZeroMemory(protectionKey);
        }
    }

    private async Task<GovernedCommandResponse?> ReadReceiptAsync(GovernedCommandInstallation installation,
        GovernedCommandContext context, string operation, string stream, string intent, byte[] protectionKey,
        Func<bool> ingressIsCurrent, CancellationToken token)
    {
        GovernedOperationIndex? index = (await _store.ReadAsync<GovernedOperationIndex>(installation, operation, token)
            .ConfigureAwait(false)).Value;
        if (index is null)
            return null;
        if (!await AuthorizedAsync(installation, context, GovernedCommandPhase.Receipt, ingressIsCurrent, token).ConfigureAwait(false))
            return new(GovernedCommandStatus.Refused);
        if (index.Intent != intent || index.Stream != stream)
            return new(GovernedCommandStatus.Conflict);
        if (index.Record != "record/" + operation)
            return new(GovernedCommandStatus.Unknown);
        GovernedStreamState? tail = (await _store.ReadAsync<GovernedStreamState>(installation, stream, token)
            .ConfigureAwait(false)).Value;
        if (tail is { Erased: true })
            return new(GovernedCommandStatus.NotFound);
        if (tail is null || !tail.Records.Contains(index.Record, StringComparer.Ordinal))
            return new(GovernedCommandStatus.Unknown);
        var record = await ReadRecordAsync(installation, index.Record, protectionKey, token).ConfigureAwait(false);
        if (record.Audit.Intent != intent || record.Audit.OperationIndex != operation
            || !await AuthorizedAsync(installation, context, GovernedCommandPhase.Receipt, ingressIsCurrent, token).ConfigureAwait(false))
            return new(GovernedCommandStatus.Refused);
        // Reobserve the exact active tail after opening the protected receipt. Erasure wins over disclosure.
        GovernedStreamState? current = (await _store.ReadAsync<GovernedStreamState>(installation, stream, token)
            .ConfigureAwait(false)).Value;
        return current is { Erased: false } && current.Records.Contains(index.Record, StringComparer.Ordinal)
            && await AuthorizedAsync(installation, context, GovernedCommandPhase.Receipt, ingressIsCurrent, token).ConfigureAwait(false)
            ? new(GovernedCommandStatus.Committed, record.Receipt) : new(GovernedCommandStatus.Refused);
    }

    private (GovernedCommitRecord Record, GovernedStreamState Tail) BuildRecord(GovernedCommandContext context,
        AggregateIdentity target, GovernedStreamState? tail, GovernedCommandEffect effect, string address, string operation,
        string intent)
    {
        GovernedCommandRequest request = context.Request;
        SubmitCommandRequest command = request.Command;
        string correlation = command.CorrelationId ?? command.MessageId;
        DateTimeOffset now = _clock.GetUtcNow().ToUniversalTime();
        long first = checked((tail?.EventCount ?? 0) + 1);
        long last = checked(first + effect.Events.Length - 1);
        long auditSequence = checked((tail?.AuditSequence ?? 0) + 1);
        SourceProof proof = tail?.SourceProof ?? SourceProofCodec.CreateSeed(target, UniqueIdHelper.GenerateSortableUniqueStringId());
        var events = new EventEnvelope[effect.Events.Length];
        for (int i = 0; i < events.Length; i++)
        {
            GovernedDomainEvent item = effect.Events[i];
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(item.Payload, JsonSerializerOptions.Web);
            string id = UniqueIdHelper.GenerateSortableUniqueStringId();
            EventIdentityValidator.ValidateForWrite(target.TenantId, target.Domain, target.AggregateId,
                target.Domain, item.Type, id, correlation, command.MessageId, first + i);
            var envelope = new EventEnvelope(id, target.AggregateId, target.Domain, target.TenantId, target.Domain,
                first + i, 0, now, correlation, command.MessageId, request.PrincipalId, request.Contract,
                item.Type, 1, "json", payload, null);
            events[i] = envelope with { ApplicationPayloadDigest = EventLogicalDigest.Compute(envelope, "json", EventLogicalDigest.HashPayload(payload)) };
            proof = SourceProofCodec.Extend(proof, events[i]);
        }

        var audit = new GovernedAuditEntry(target.TenantId, target.Domain, target.AggregateId, command.CommandType,
            request.Contract, request.PrincipalId, request.PrincipalType, context.Origin, command.MessageId, correlation,
            operation, intent, request.ExpectedRevision, effect.NewDomainRevision, auditSequence, tail?.AuditDigest ?? "",
            now, first, last, [.. events.Select(item => item.ApplicationPayloadDigest!)],
            GovernedRecordCodec.Digest(effect.Result), GovernedRecordCodec.Digest(request.Evidence),
            GovernedRecordCodec.Digest(command.Extensions));
        string digest = GovernedRecordCodec.Digest(audit);
        var receipt = new GovernedCommandReceipt(command.MessageId, correlation, now, first, last, effect.NewDomainRevision,
            auditSequence, digest, effect.Result.Clone());
        return (new GovernedCommitRecord(receipt, audit, request.Evidence.Clone(), command.Extensions, events),
            new GovernedStreamState(last, effect.NewDomainRevision, auditSequence, digest, proof,
                [.. (tail?.Records ?? []), address], 0, false));
    }

    private async Task<GovernedCommandInstallation?> ResolveAsync(string tenant, CancellationToken token)
    {
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonical) || canonical != tenant)
            return null;
        var target = await _authority.ResolveAsync(tenant, token).ConfigureAwait(false);
        return IsValid(tenant, target) && await _store.IsQualifiedAsync(target!, token).ConfigureAwait(false) ? target : null;
    }

    private async Task<bool> IsCurrentAsync(GovernedCommandInstallation target, CancellationToken token)
    {
        var current = await _authority.ResolveAsync(target.Tenant, token).ConfigureAwait(false);
        return IsValid(target.Tenant, current) && target.InstallationId == current!.InstallationId
            && target.Fence == current.Fence && target.SidecarAppId == current.SidecarAppId
            && target.Component == current.Component && target.DaprRuntimeVersion == current.DaprRuntimeVersion;
    }

    private async Task<bool> AuthorizedAsync(GovernedCommandInstallation installation,
        GovernedCommandContext context, GovernedCommandPhase phase, Func<bool> ingressIsCurrent, CancellationToken token)
        => ingressIsCurrent() && await IsCurrentAsync(installation, token).ConfigureAwait(false)
            && await _authority.AuthorizeAsync(installation, context, phase, token).ConfigureAwait(false)
            && ingressIsCurrent()
            && await IsCurrentAsync(installation, token).ConfigureAwait(false);

    private bool IsValid(string tenant, GovernedCommandInstallation? target)
        => target is not null && target.Tenant == tenant && target.ValidUntil.Offset == TimeSpan.Zero
            && target.ValidUntil > _clock.GetUtcNow() && Text(target.InstallationId, 128)
            && Text(target.Component, 128) && !string.Equals(target.Component, "statestore", StringComparison.OrdinalIgnoreCase)
            && Text(target.SidecarAppId, 128) && Text(target.Fence, 256) && Text(target.DaprRuntimeVersion, 128);

    private async Task<GovernedStoreValue<GovernedOwnerState>> ReadAnchorAsync(GovernedCommandInstallation target, CancellationToken token)
    {
        var stored = await _store.ReadAsync<GovernedOwnerState>(target, Anchor, token).ConfigureAwait(false);
        return stored.Value is { } value && ExistingAnchor(target, value) ? stored : default;
    }

    private static bool ExistingAnchor(GovernedCommandInstallation target, GovernedOwnerState anchor)
        => anchor.InstallationId == target.InstallationId && anchor.Fence == target.Fence && anchor.Revision > 0
            && anchor.Pending is { Length: <= MaximumPending } && anchor.Pending.Distinct(StringComparer.Ordinal).Count() == anchor.Pending.Length;

    private static string OperationKey(GovernedCommandInstallation installation, GovernedCommandRequest request, byte[] key)
        => "operation/" + GovernedRecordCodec.Index(key, "operation", installation.Tenant, request.Contract, request.OperationKey);

    private static string StreamKey(GovernedCommandInstallation installation, AggregateIdentity target, byte[] key)
        => "stream/" + GovernedRecordCodec.Index(key, "stream", installation.Tenant, target.Domain, target.AggregateId);

    private static CancellationTokenSource CreateBudget(CancellationToken cancellationToken)
    {
        var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        return budget;
    }

    private static bool TryValidate(GovernedCommandRequest request, string origin, out AggregateIdentity? target)
    {
        target = null;
        if (request?.Command is not { } command || !Text(origin, 128) || !Text(request.PrincipalId, 200)
            || !Text(request.PrincipalType, 64) || !Text(request.Contract, 128) || !Text(request.OperationKey, 256)
            || request.ExpectedRevision < 0 || !Text(command.CommandType, 300) || !Text(command.MessageId, 200)
            || CurrentBindingGuard.IsCurrentRead(command.CommandType)
            || (IdentityOperationCatalog.RequiresAdmission(command.CommandType) && CurrentBindingGuard.HasMarker(command.Payload))
            || command.MessageId.StartsWith("wrk-", StringComparison.Ordinal)
            || command.CorrelationId is not null && !Text(command.CorrelationId, 200)
            || command.IdempotencyKey is not null || !TenantCanonicalizer.TryCanonicalize(command.Tenant, out string tenant)
            || command.Tenant != tenant || !BoundedObject(command.Payload, 262_144) || !BoundedObject(request.Evidence, 262_144)
            || command.Extensions is { Count: > 32 } || command.Extensions?.Any(item => !Text(item.Key, 128)
                || !Text(item.Value, 4096) || item.Key.StartsWith("identity:", StringComparison.OrdinalIgnoreCase)
                || item.Key.StartsWith("actor:", StringComparison.OrdinalIgnoreCase)
                || item.Key.StartsWith("gateway:", StringComparison.OrdinalIgnoreCase)
                || item.Key.StartsWith("eventstore:", StringComparison.OrdinalIgnoreCase)) == true)
            return false;
        target = new AggregateIdentity(command.Tenant, command.Domain, command.AggregateId);
        return target.Domain == command.Domain;
    }

    private static bool ValidateEffect(GovernedCommandEffect effect, long expected)
        => effect.NewDomainRevision > expected && effect.Events is { Length: > 0 and <= 16 }
            && effect.Events.All(item => item is not null && Text(item.Type, 256)
                && !CurrentBindingGuard.IsCurrentEvent(item.Type) && BoundedObject(item.Payload, 65_536))
            && BoundedObject(effect.Result, 65_536);

    private static bool Text(string? value, int max)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);

    private static bool BoundedObject(JsonElement value, int max)
        => value.ValueKind == JsonValueKind.Object && value.GetRawText().Length <= max && UniqueNames(value);

    private static bool UniqueNames(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.Object => value.EnumerateObject().Select(member => member.Name).Distinct(StringComparer.Ordinal).Count()
                == value.EnumerateObject().Count() && value.EnumerateObject().All(member => UniqueNames(member.Value)),
            JsonValueKind.Array => value.EnumerateArray().All(UniqueNames),
            _ => true,
        };

    private static string CanonicalInputDigest(JsonElement input)
        => Hexalith.EventStore.DomainService.CanonicalIntentPayload.Sha256CanonicalJson(
            JsonSerializer.SerializeToUtf8Bytes(input, JsonSerializerOptions.Web));
}
