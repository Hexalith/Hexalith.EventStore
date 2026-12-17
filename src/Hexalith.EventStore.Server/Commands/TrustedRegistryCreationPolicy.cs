using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Projections;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>Checks committed Works Registry authority immediately before trusted child creation.</summary>
public sealed class TrustedRegistryCreationPolicy(
    IActorProxyFactory actorProxyFactory,
    IOptions<EventStoreActorOptions> actorOptions,
    IEventPayloadProtectionService payloadProtection,
    IEnumerable<IRegistryChildCreationEvidenceAdapter> adapters)
{
    /// <summary>Gets the delegated purpose for creating an authorized child.</summary>
    public const string Purpose = "works.registry-child-create";

    /// <summary>Identifies the Works command that always requires Registry evidence on trusted dispatch.</summary>
    public static bool AppliesTo(string? domain, string? commandType)
        => commandType is not null
            && string.Equals(domain, "work", StringComparison.Ordinal)
            && string.Equals(CommandDiscriminatorCompatibility.LookupKey(commandType), "CreateWorkItem", StringComparison.Ordinal);

    /// <summary>Compares the real command and exact source occurrence with a fresh committed Registry fold.</summary>
    internal async Task<RegistryCreationDecision> ValidateAsync(
        TrustedEffectAdmission admission,
        ReadOnlyMemory<byte> commandPayload,
        CancellationToken cancellationToken)
    {
        EffectIdentity effect = admission.Submission.Identity;
        if (effect is not
                {
                    SourceDomain: "work-tree",
                    SourceAggregate: "registry",
                    EffectKind: EffectKindCatalog.Registry,
                    Ordinal: EffectKindCatalog.PrimaryTargetOrdinal,
                }
            || !string.Equals(admission.Context.Purpose, Purpose, StringComparison.Ordinal))
        {
            return RegistryCreationDecision.Denied;
        }

        IRegistryChildCreationEvidenceAdapter[] configured = [.. adapters.Take(2)];
        if (configured.Length != 1)
        {
            return RegistryCreationDecision.Unavailable;
        }

        IRegistryChildCreationEvidenceAdapter adapter = configured[0];
        RegistryChildCreation? command;
        try
        {
            command = adapter.ReadCommand(commandPayload);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or JsonException
            or InvalidOperationException or KeyNotFoundException)
        {
            return RegistryCreationDecision.Denied;
        }
        if (command is null
            || !string.Equals(command.Tenant, effect.Tenant, StringComparison.Ordinal)
            || !string.Equals(command.Child, effect.TargetAggregate, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(command.Parent)
            || string.Equals(command.Parent, command.Child, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(command.ReservationId)
            || command.FencingToken <= 0
            || !EffectIdentityCodec.IsMessageId("wrk-" + command.ReservedPayloadDigest))
        {
            return RegistryCreationDecision.Denied;
        }

        try
        {
            var registry = new AggregateIdentity(effect.Tenant, "work-tree", "registry");
            IAggregateActor source = actorProxyFactory.CreateActorProxy<IAggregateActor>(
                new ActorId(registry.ActorId), actorOptions.Value.AggregateActorTypeName);
            // The aggregate actor reads metadata and all committed events in one serialized turn.
            EventEnvelope[] committed = await source.GetEventsAsync(0).ConfigureAwait(false);
            if (committed.Length == 0 || committed[0].SequenceNumber != 1)
            {
                return RegistryCreationDecision.Unavailable;
            }

            ProjectionEventReadabilityResult readable = await ProjectionEventWireBuilder.BuildAsync(
                payloadProtection, registry, committed, cancellationToken).ConfigureAwait(false);
            if (readable.Events is null)
            {
                return RegistryCreationDecision.Unavailable;
            }

            if (effect.SourceEnvelopeSequence > readable.Events.Length)
            {
                return RegistryCreationDecision.Denied;
            }

            var authorization = readable.Events[(int)(effect.SourceEnvelopeSequence - 1)];
            if (!HasTypeName(authorization.EventTypeName, "ChildCreateAuthorized")
                || !string.Equals(authorization.MessageId, admission.Context.CausationId, StringComparison.Ordinal)
                || adapter.ReadAuthorization(authorization) != command
                || adapter.FoldCreating(readable.Events, effect.TargetAggregate) is not { } current
                || current.Creation != command
                || current.AuthorizationSequence != effect.SourceEnvelopeSequence)
            {
                return RegistryCreationDecision.Denied;
            }

            return RegistryCreationDecision.Authorized;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return RegistryCreationDecision.Unavailable;
        }
    }

    private static bool HasTypeName(string? actual, string name)
        => string.Equals(actual, name, StringComparison.Ordinal)
            || actual?.EndsWith("." + name, StringComparison.Ordinal) == true;
}
