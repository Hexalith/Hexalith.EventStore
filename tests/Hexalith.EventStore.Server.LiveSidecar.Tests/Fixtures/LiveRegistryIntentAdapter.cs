using System.Security.Cryptography;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Commands;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

internal sealed class LiveRegistryIntentAdapter : IIdempotencyIntentAdapter
{
    public string CommandType => "CreateWorkItem";

    public string AdapterId => "works-registry-fixture";

    public string OperationId => "create-work-item";

    public int DescriptorVersion => 1;

    public IdempotencyReplayRetentionTier RetentionTier => IdempotencyReplayRetentionTier.Mutation;

    public IdempotencyCanonicalIntent CreateIntent(IdempotencyIntentCommand command)
        => new($"{command.Tenant}/{command.Domain}/{command.AggregateId}", command.Payload,
            SemanticOptions: null, PolicyVersion: "registry-proof-v1", DelegatedTaskScope: null, CredentialScope: null);

    /// <summary>Computes the signed intent for the configured fixture profile.</summary>
    internal static string ComputeDigest(TrustedEffectSubmission submission, IIdempotencyIntentAdapter? adapter = null)
    {
        adapter ??= new LiveRegistryIntentAdapter();
        EffectIdentity identity = submission.Identity;
        IdempotencyCanonicalIntent intent = adapter.CreateIntent(new IdempotencyIntentCommand(
            submission.CommandType, identity.Tenant, identity.TargetDomain, identity.TargetAggregate, submission.CommandPayload, null));
        return EffectIdentityCodec.RenderDigest(SHA256.HashData(new CanonicalIdempotencyIntentEncoder().Encode(
            adapter.AdapterId, adapter.OperationId, adapter.DescriptorVersion, adapter.RetentionTier, intent)));
    }
}
