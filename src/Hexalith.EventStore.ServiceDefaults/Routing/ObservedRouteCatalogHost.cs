using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Routing;

using Microsoft.Extensions.Primitives;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Derives all fingerprints from independent local facts and compares complete declaration and target inventories.</summary>
public sealed class ObservedRouteCatalogHost : IRouteCatalogHostObserver
{
    private readonly Func<CancellationToken, Task<RouteCatalogHostObservation>> _capture;
    private readonly Func<IChangeToken?>? _getChangeToken;
    private readonly TimeProvider _timeProvider;
    private long _invalidationEpoch;
    private ValidatedObservation? _validated;

    /// <summary>Creates a host observer whose <see cref="ObserveAsync"/> captures independent local facts on every call while hot-path bounded admissions honor <see cref="RouteCatalogHostOptions.HostObservationReuseWindow"/>.</summary>
    /// <param name="capture">The host observation capture delegate.</param>
    public ObservedRouteCatalogHost(Func<CancellationToken, Task<RouteCatalogHostObservation>> capture)
        : this(capture, getChangeToken: null, timeProvider: null) { }

    /// <summary>Creates a host observer with optional invalidation change-token and clock seams for bounded hot-path observation reuse.</summary>
    /// <param name="capture">The host observation capture delegate.</param>
    /// <param name="getChangeToken">Optional provider returning a change token snapped before each capture.</param>
    /// <param name="timeProvider">Optional monotonic clock used to bound reuse age.</param>
    internal ObservedRouteCatalogHost(
        Func<CancellationToken, Task<RouteCatalogHostObservation>> capture,
        Func<IChangeToken?>? getChangeToken,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(capture);
        _capture = capture;
        _getChangeToken = getChangeToken;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Calculates the observed host identity; no candidate-supplied fingerprint participates in a preimage.</summary>
    public static RouteCatalogHostIdentity Identity(RouteCatalogHostObservation observation) => Identity(observation, out _);

    private static RouteCatalogHostIdentity Identity(RouteCatalogHostObservation observation, out ObservedRouteCatalogInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (string.IsNullOrWhiteSpace(observation.HostId) || string.IsNullOrWhiteSpace(observation.AppId)
            || observation.Declarations is null || observation.Targets is null || observation.RequiredHostIds is not { Count: > 0 }
            || observation.TopologyDocuments is not { Count: > 0 } || observation.TopologyDocuments.Any(d => d is not { Length: > 0 })
            || observation.AuthenticationProfile is not { Length: > 0 }
            || observation.AuthorityCoordinates is not { StateStore.Length: > 0, StateKey.Length: > 0, HttpEndpoint.Length: > 0 }
            || observation.AdmissionPolicies is null || observation.ProjectionCapabilities is null || observation.AuxiliaryOperations is null
            || observation.ProjectionCapabilities.Any(c => c.AppId != observation.AppId || string.IsNullOrWhiteSpace(c.Fingerprint)
                || c.ProjectionTypes is not { Count: > 0 } || c.ProjectionTypes.Distinct(StringComparer.Ordinal).Count() != c.ProjectionTypes.Count)
            || observation.ProjectionCapabilities.Select(c => (c.Domain, c.ContractVersion)).Distinct().Count() != observation.ProjectionCapabilities.Count
            || observation.AuxiliaryOperations.Any(a => a.AppId != observation.AppId || string.IsNullOrWhiteSpace(a.Operation))
            || observation.AuxiliaryOperations.Select(a => (a.Domain, a.Method)).Distinct().Count() != observation.AuxiliaryOperations.Count)
            throw new RouteCatalogUnavailableException("Independent host inventory, loaded topology and authentication observations are required.", RouteCatalogRefusalReason.Configuration);
        inventory = new(observation);
        observation = inventory.Observation;
        string inventoryDigest = Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            admission = observation.AdmissionPolicies!.OrderBy(a => a.RouteId, StringComparer.Ordinal).Select(inventory.Admission).ToArray(),
            capabilities = observation.ProjectionCapabilities!.OrderBy(c => c.Domain, StringComparer.Ordinal).ThenBy(c => c.ContractVersion, StringComparer.Ordinal)
                .Select(c => new { c.AppId, c.Domain, c.ContractVersion, c.Fingerprint, types = c.ProjectionTypes.Order(StringComparer.Ordinal).ToArray() }).ToArray(),
            auxiliary = observation.AuxiliaryOperations!.OrderBy(a => a.Domain, StringComparer.Ordinal).ThenBy(a => a.Method, StringComparer.Ordinal).ToArray(),
            declarations = observation.Declarations.OrderBy(d => d.RouteId, StringComparer.Ordinal).Select(inventory.Declaration).ToArray(),
            operations = observation.Operations?.OrderBy(o => o.RouteId, StringComparer.Ordinal).Select(inventory.Operation).ToArray(),
            targets = observation.Targets.OrderBy(t => t.RouteId, StringComparer.Ordinal).Select(t => new
            { t.RouteId, t.DeclarationDigest, t.AppId, t.Method, t.ContractVersion, t.CredentialKind, t.Operation, t.IsRuntimeOverride, t.ResolverTenantPattern }).ToArray(),
        }));
        string topology = Hash(JsonSerializer.SerializeToUtf8Bytes(new
        {
            hosts = observation.RequiredHostIds.Order(StringComparer.Ordinal).ToArray(),
            documents = observation.TopologyDocuments.Select(Hash).ToArray(),
            authority = observation.AuthorityCoordinates,
            receiver = observation.ReceiverSurface,
        }));
        if (observation.SelectedAppIds is not null || observation.DeclaredInvocations is not null)
        {
            if (observation.SelectedAppIds is null || observation.DeclaredInvocations is null
                || !observation.SelectedAppIds.Contains(observation.AppId, StringComparer.Ordinal)
                || observation.SelectedAppIds.Any(string.IsNullOrWhiteSpace)
                || observation.SelectedAppIds.Distinct(StringComparer.Ordinal).Count() != observation.SelectedAppIds.Count
                || observation.DeclaredInvocations.Any(invocation => string.IsNullOrWhiteSpace(invocation.CallerAppId)
                    || string.IsNullOrWhiteSpace(invocation.Method) || invocation.HttpMethods is not { Count: > 0 }))
                throw new RouteCatalogUnavailableException("An exact selected application and declared caller inventory is required.", RouteCatalogRefusalReason.Configuration);
            topology = Hash(JsonSerializer.SerializeToUtf8Bytes(new
            {
                topology, selectedApps = observation.SelectedAppIds.Order(StringComparer.Ordinal).ToArray(),
                declaredInvocations = observation.DeclaredInvocations.OrderBy(invocation => invocation.CallerAppId, StringComparer.Ordinal)
                    .ThenBy(invocation => invocation.Method, StringComparer.Ordinal).ToArray(),
            }));
        }
        string? executable = null;
        if (observation.ExecutableOwners is { } owners)
        {
            if (owners.Count == 0 || owners.Any(owner => string.IsNullOrWhiteSpace(owner.Key)
                || owner.Value is not { Length: 64 } || !owner.Value.All(char.IsAsciiHexDigitLower)))
                throw new RouteCatalogUnavailableException("The actual executable owner identities are incomplete.", RouteCatalogRefusalReason.Inventory);
            executable = Hash(JsonSerializer.SerializeToUtf8Bytes(owners.OrderBy(owner => owner.Key, StringComparer.Ordinal).ToArray()));
        }
        return new(observation.HostId, observation.AppId, inventoryDigest, topology, Hash(observation.AuthenticationProfile)) { ExecutableDigest = executable };
    }

    /// <inheritdoc/>
    public Task<RouteCatalogHostIdentity> ObserveAsync(RouteCatalogActivation activation, RouteCatalogStateCoordinates coordinates, CancellationToken cancellationToken)
        => ObserveCoreAsync(activation, validatedBinding: null, coordinates, cancellationToken);

    /// <summary>Reuses the exact activation binding already computed by <see cref="RouteCatalogAuthority"/> for this same frozen activation.</summary>
    internal Task<RouteCatalogHostIdentity> ObserveWithValidatedBindingAsync(RouteCatalogActivation activation, string validatedBinding,
        RouteCatalogStateCoordinates coordinates, CancellationToken cancellationToken)
    {
        if (validatedBinding is not { Length: 64 } || !validatedBinding.All(char.IsAsciiHexDigitLower))
            throw new ArgumentException("Validated activation binding must be a 64-character lowercase SHA-256 hex digest.", nameof(validatedBinding));
        return ObserveCoreAsync(activation, validatedBinding, coordinates, cancellationToken);
    }

    /// <summary>Reuses a recently verified host identity for the exact same frozen activation, binding, expected identity, coordinates, and unchanged host tokens within <paramref name="maxAge"/>; otherwise captures fresh local facts.</summary>
    internal Task<RouteCatalogHostIdentity> ObserveBoundedWithValidatedBindingAsync(
        RouteCatalogActivation activation,
        string validatedBinding,
        RouteCatalogHostIdentity expectedIdentity,
        RouteCatalogStateCoordinates coordinates,
        TimeSpan maxAge,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activation);
        ArgumentNullException.ThrowIfNull(expectedIdentity);
        ArgumentNullException.ThrowIfNull(coordinates);
        if (validatedBinding is not { Length: 64 } || !validatedBinding.All(char.IsAsciiHexDigitLower))
            throw new ArgumentException("Validated activation binding must be a 64-character lowercase SHA-256 hex digest.", nameof(validatedBinding));
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<RouteCatalogHostIdentity>(cancellationToken);
        if (maxAge > TimeSpan.Zero
            && Volatile.Read(ref _validated) is { } validated
            && validated.Binding == validatedBinding
            && validated.Identity == expectedIdentity
            && validated.Coordinates == coordinates
            && (validated.ChangeToken is null || !validated.ChangeToken.HasChanged)
            && _timeProvider.GetElapsedTime(validated.ObservedAtTicks) is TimeSpan elapsed
            && elapsed >= TimeSpan.Zero
            && elapsed <= maxAge)
        {
            return Task.FromResult(validated.Identity);
        }

        return ObserveCoreAsync(activation, validatedBinding, coordinates, cancellationToken);
    }

    /// <summary>Clears any retained host observation and advances the invalidation epoch so concurrent in-flight captures cannot resurrect stale state.</summary>
    internal void Invalidate()
    {
        Interlocked.Increment(ref _invalidationEpoch);
        Volatile.Write(ref _validated, null);
    }

    private void PublishValidated(ValidatedObservation next, long captureEpoch)
    {
        if (next.ChangeToken?.HasChanged == true)
        {
            return;
        }

        while (true)
        {
            if (Volatile.Read(ref _invalidationEpoch) != captureEpoch)
            {
                return;
            }

            ValidatedObservation? existing = Volatile.Read(ref _validated);
            if (existing is not null && existing.ObservedAtTicks > next.ObservedAtTicks)
            {
                return;
            }

            if (ReferenceEquals(Interlocked.CompareExchange(ref _validated, next, existing), existing))
            {
                if (Volatile.Read(ref _invalidationEpoch) != captureEpoch)
                {
                    _ = Interlocked.CompareExchange(ref _validated, null, next);
                }

                return;
            }
        }
    }

    private async Task<RouteCatalogHostIdentity> ObserveCoreAsync(RouteCatalogActivation activation, string? validatedBinding,
        RouteCatalogStateCoordinates coordinates, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activation);
        ArgumentNullException.ThrowIfNull(coordinates);
        long captureEpoch = Volatile.Read(ref _invalidationEpoch);
        long observedAtTicks = _timeProvider.GetTimestamp();
        IChangeToken? changeToken = _getChangeToken?.Invoke();
        try
        {
            RouteCatalogHostObservation actual = await _capture(cancellationToken).ConfigureAwait(false);
            if (actual.AuthorityCoordinates != coordinates)
                throw new RouteCatalogUnavailableException("Observed authority coordinates disagree with the effective state store.", RouteCatalogRefusalReason.Configuration);
            RouteCatalogHostIdentity identity = Identity(actual, out var inventory);
            actual = inventory.Observation;
            // The activation binding validates every candidate field. A later fresh capture with
            // the same complete host identity has the same executable, topology, auth and policy
            // facts that already passed the structural walk for this exact activation.
            string binding = validatedBinding ?? RouteCatalogActivationBinding.ComputeDigest(activation);
            ValidatedObservation? validated = Volatile.Read(ref _validated);
            if (validated is not null && validated.Binding == binding && validated.Identity == identity)
            {
                PublishValidated(new ValidatedObservation(binding, identity, coordinates, observedAtTicks, changeToken), captureEpoch);
                return identity;
            }
            TechnicalHttpCatalogBinding.Validate(activation);
            var expectedTechnical = activation.TechnicalHttpReceivers?.SingleOrDefault(receiver => receiver.AppId == actual.AppId);
            bool installedTechnical = actual.ReceiverSurface?.FenceVersion == RouteCatalogTechnicalHttpPolicy.FenceVersion
                && (actual.ReceiverSurface.TechnicalHttp is not null || !actual.ReceiverSurface.Endpoints.Any(endpoint => endpoint.Http is not null));
            if (installedTechnical != (expectedTechnical is not null)
                || installedTechnical && (actual.ReceiverSurface!.TechnicalHttp is not { Count: > 0 } endpoints
                    || !TechnicalHttpCatalogBinding.Equivalent(new(actual.AppId, actual.ReceiverSurface.FenceVersion, endpoints)
                        { Invocations = actual.DeclaredInvocations }, expectedTechnical!)))
                throw new RouteCatalogUnavailableException("The complete installed technical action inventory differs from committed membership.", RouteCatalogRefusalReason.Inventory);
            RouteCatalogEnvelope envelope = RouteCatalogCodec.Decode(activation.CanonicalCatalog, activation.RootDigest);
            if (envelope.SchemaVersion == 3 && (actual.Operations is null
                || !actual.Operations.Select(o => o.RouteId).Order(StringComparer.Ordinal).SequenceEqual(actual.Declarations.Select(d => d.RouteId).Order(StringComparer.Ordinal), StringComparer.Ordinal)
                || actual.Operations.Any(o => o.Digest != inventory.Operation(o)
                    || !envelope.Operations!.Any(candidate => candidate.RouteId == o.RouteId && candidate.Digest == o.Digest))))
                throw new RouteCatalogUnavailableException("The installed owner operation schemas or eligibility differ from the proposed generation.", RouteCatalogRefusalReason.Inventory);
            if (actual.TopologyDocuments.Count < 2) throw new RouteCatalogUnavailableException("Loaded component and ACL inputs are required.", RouteCatalogRefusalReason.Configuration);
            try
            {
                using JsonDocument component = JsonDocument.Parse(actual.TopologyDocuments[0]);
                if (!component.RootElement.TryGetProperty("metadata", out var metadata)
                    || !metadata.TryGetProperty("name", out var name) || name.GetString() != coordinates.StateStore)
                    throw new RouteCatalogUnavailableException("Loaded authority component disagrees with the selected state store.", RouteCatalogRefusalReason.Topology);
                RouteCatalogTopologyValidator.ValidateDevelopment(actual.TopologyDocuments[0], actual.TopologyDocuments[1], envelope,
                    activation.RequiredHosts, actual.AppId, activation.AuxiliaryOperations, actual.ReceiverSurface,
                    actual.SelectedAppIds, actual.DeclaredInvocations);
            }
            catch (RouteCatalogValidationException failure)
            {
                throw new RouteCatalogUnavailableException("Loaded topology disagrees with the candidate: "
                    + string.Join(", ", failure.Diagnostics.Select(diagnostic => diagnostic.Code).Distinct(StringComparer.Ordinal).Take(16)) + ".", RouteCatalogRefusalReason.Topology);
            }
            if (!actual.RequiredHostIds.Order(StringComparer.Ordinal).SequenceEqual(activation.RequiredHosts.Select(h => h.HostId).Order(StringComparer.Ordinal), StringComparer.Ordinal)
                || actual.Declarations.Select(d => d.RouteId).Distinct(StringComparer.Ordinal).Count() != actual.Declarations.Count
                || actual.Targets.Select(t => t.RouteId).Distinct(StringComparer.Ordinal).Count() != actual.Targets.Count)
                throw new RouteCatalogUnavailableException("The proposed declarations, executable targets or exact host inventory disagree with actual local registrations.", RouteCatalogRefusalReason.Inventory);
            // Each digest is computed from this fresh local observation. Reuse it only within this
            // validation instead of rehashing every candidate for every target and declaration;
            // the observation-owned inventory memo computes each owned or decoded document once.
            Dictionary<string, string> actualDeclarationDigests = actual.Declarations.ToDictionary(d => d.RouteId,
                inventory.Declaration, StringComparer.Ordinal);
            ILookup<string, string> committedDeclarationDigests = envelope.Declarations.ToLookup(d => d.RouteId,
                inventory.Declaration, StringComparer.Ordinal);
            ILookup<string, RouteCatalogEntry> committedRoutes = envelope.Routes.ToLookup(r => r.RouteId, StringComparer.Ordinal);
            if (actual.Targets.Any(t => !actualDeclarationDigests.TryGetValue(t.RouteId, out string? digest)
                    || digest != t.DeclarationDigest)
                || actualDeclarationDigests.Any(d => !committedDeclarationDigests[d.Key].Contains(d.Value, StringComparer.Ordinal))
                || actual.Targets.Any(t => !committedRoutes[t.RouteId].Any(r => r.DeclarationDigest == t.DeclarationDigest
                    && r.AppId == t.AppId && r.Method == t.Method && r.ContractVersion == t.ContractVersion && r.CredentialKind == t.CredentialKind
                    && r.Operation == t.Operation && r.IsRuntimeOverride == t.IsRuntimeOverride && r.ResolverTenantPattern == t.ResolverTenantPattern))
                || envelope.Routes.Where(r => r.AppId == actual.AppId).Any(r => !actual.Targets.Any(t => t.RouteId == r.RouteId)))
                throw new RouteCatalogUnavailableException("The proposed declarations, executable targets or exact host inventory disagree with actual local registrations.", RouteCatalogRefusalReason.Inventory);
            var localAdmission = envelope.Idempotency.Where(a => a.ConsumerAppId == actual.AppId).ToArray();
            // Capture each freshly observed serialized record once. This preserves the prior
            // ordinal serialized-record equality without repeating serialization for every pair.
            var installedAuxiliary = actual.AuxiliaryOperations!.Select(operation => JsonSerializer.Serialize(operation))
                .ToHashSet(StringComparer.Ordinal);
            if (actual.AdmissionPolicies!.Any(a => a.ConsumerAppId != actual.AppId)
                || actual.AdmissionPolicies!.Select(a => a.RouteId).Distinct(StringComparer.Ordinal).Count() != actual.AdmissionPolicies!.Count
                || localAdmission.Any(a => !actual.AdmissionPolicies!.Any(installed => installed.RouteId == a.RouteId
                    && inventory.Admission(installed) == inventory.Admission(a)))
                || envelope.Routes.Where(r => r.AppId == actual.AppId && r.Method == "project/v2").Any(r =>
                    !envelope.Declarations.Any(d => d.RouteId == r.RouteId && d.Kind == "projection"
                        && (activation.ProjectionCapabilities ?? []).Any(c => c.AppId == actual.AppId && c.Domain == d.Domain
                            && c.ContractVersion == r.ContractVersion && c.ProjectionTypes.Contains(d.ProjectionType!, StringComparer.Ordinal))))
                || (activation.ProjectionCapabilities ?? []).Where(c => c.AppId == actual.AppId).Any(c =>
                    !actual.ProjectionCapabilities!.Any(installed => installed.AppId == c.AppId && installed.Domain == c.Domain
                        && installed.ContractVersion == c.ContractVersion && installed.Fingerprint == c.Fingerprint
                        && installed.ProjectionTypes.Order(StringComparer.Ordinal).SequenceEqual(c.ProjectionTypes.Order(StringComparer.Ordinal), StringComparer.Ordinal)))
                || (activation.AuxiliaryOperations ?? []).Where(a => a.AppId == actual.AppId).Any(a => !installedAuxiliary.Contains(JsonSerializer.Serialize(a))))
                throw new RouteCatalogUnavailableException("The proposed admission, named projection capability or auxiliary operation disagrees with installed local policy.", RouteCatalogRefusalReason.Inventory);
            PublishValidated(new ValidatedObservation(binding, identity, coordinates, observedAtTicks, changeToken), captureEpoch);
            return identity;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            Invalidate();
            throw;
        }
    }

    private sealed record ValidatedObservation(
        string Binding,
        RouteCatalogHostIdentity Identity,
        RouteCatalogStateCoordinates Coordinates,
        long ObservedAtTicks,
        IChangeToken? ChangeToken);

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
