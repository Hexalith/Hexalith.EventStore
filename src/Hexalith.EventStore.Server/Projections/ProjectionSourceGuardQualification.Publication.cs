using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Projections;

internal sealed partial class ProjectionSourceGuardQualification
{
    private async Task<ProjectionSourceGuardQualificationResult> PublishBaselineAsync(AggregateIdentity identity, string projection,
        NamedProjectionRouteCatalogEntry catalog, IAggregateActor source, SourceProofInspection before,
        ProjectionDeliveryStateReadResult original, ProjectionLifecycleSnapshot idle, ProjectionEventDto[] events, bool resume,
        ProjectionOwnerProof? existing, CancellationToken cancellationToken)
    {
        SourceProof head = before.Proof!;
        ProjectionSourceGuardQualificationResult Result(string reason) => new(false, false, reason, head.HeadSequence);
        var request = new ProjectionDispatchRequest(new(identity.TenantId, identity.Domain, identity.AggregateId, events)
        {
            NativeSourceProof = SourceProofCodec.ToNative(head),
            RebuildSourceHeadSequence = head.HeadSequence,
            RebuildSourceHeadMessageId = head.HeadMessageId,
            RebuildFirstOwner = true,
        }, [projection], head.HeadMessageId!, catalog.CatalogFingerprint);

        // A lost commit, verification or cleanup reply may leave a terminal selection.
        // Reclaim only the digest-matched original, without another stage or promotion.
        if (existing is not null) return await ReclaimSelectedAsync(existing, idle).ConfigureAwait(false);

        // A retry uses the same native batch and immutable request digest. Each operator attempt
        // takes its own fence so a concurrent retry cannot release another caller's promotion.
        string operation = UniqueIdHelper.GenerateSortableUniqueStringId();
        // Null means the call may have acquired its fence without returning a reply.
        bool? rebuild = null, promotion = false;
        try
        {
            rebuild = await lifecycle.BeginRebuildAsync(identity, projection, operation, cancellationToken).ConfigureAwait(false);
            if (rebuild == false) return Result("delivery_in_progress");
            promotion = null;
            promotion = await lifecycle.BeginRebuildPromotionAsync(identity, projection, operation, cancellationToken).ConfigureAwait(false);
            if (promotion == false) return Result("delivery_in_progress");
            var fenced = new ProjectionLifecycleSnapshot(ProjectionLifecyclePhase.Rebuilding, checked(idle.Revision + 2));
            ProjectionDispatchRequest? prepared = await transport.PrepareReplayRequestAsync(catalog, request, cancellationToken).ConfigureAwait(false);
            if (prepared is null) return Result("delivery_reconciliation_required");
            foreach (ProjectionMappedReplayAction action in new[] { ProjectionMappedReplayAction.Stage,
                ProjectionMappedReplayAction.Commit, ProjectionMappedReplayAction.Verify })
            {
                if (resume && action == ProjectionMappedReplayAction.Stage) continue;
                if (!await StillAdmittedAsync(fenced).ConfigureAwait(false))
                {
                    if (action == ProjectionMappedReplayAction.Commit
                        && await lifecycle.ReadSnapshotAsync(identity, projection, cancellationToken).ConfigureAwait(false) == fenced)
                    {
                        // Only the original uncommitted candidate may be compensated. Its
                        // terminal abort remains a barrier against delayed commit attempts.
                        if (!Succeeded(await transport.InvokeReplayAsync(catalog, prepared, ProjectionMappedReplayAction.Abort,
                            cancellationToken).ConfigureAwait(false))) return Result("delivery_reconciliation_required");
                    }
                    return Result("head_changed");
                }
                ProjectionDispatchResponse? response = await transport.InvokeReplayAsync(catalog, prepared, action, cancellationToken).ConfigureAwait(false);
                if (!Succeeded(response)) return Result("delivery_reconciliation_required");
            }
        }
        finally
        {
            // Cancellation cannot abandon a live operator fence. A failed release must not
            // produce a successful response, even if a terminal receipt can already be read.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                if (promotion != false && !await lifecycle.CompleteRebuildPromotionAsync(identity, projection, operation, cleanup.Token).ConfigureAwait(false)
                    && promotion == true) throw new ProjectionDeliveryHistoryValidationException("delivery_in_progress");
            }
            finally
            {
                if (rebuild != false && !await lifecycle.CompleteRebuildAsync(identity, projection, operation, cleanup.Token).ConfigureAwait(false)
                    && rebuild == true) throw new ProjectionDeliveryHistoryValidationException("delivery_in_progress");
            }
        }

        var completed = new ProjectionLifecycleSnapshot(ProjectionLifecyclePhase.Idle, checked(idle.Revision + 4));
        ProjectionOwnerProofResult selected = await owners.ReadAsync(identity, catalog, projection, completed, cancellationToken).ConfigureAwait(false);
        return await ReclaimSelectedAsync(selected.Proof, completed).ConfigureAwait(false);

        async Task<ProjectionSourceGuardQualificationResult> ReclaimSelectedAsync(ProjectionOwnerProof? proof, ProjectionLifecycleSnapshot snapshot)
        {
            if (proof is null || !ProjectionDeliveryIdempotencyCoordinator.ValidOwnerProof(proof, identity, projection)
                || proof.Selection.AppliedSequence != head.HeadSequence || proof.Selection.MessageId != head.HeadMessageId
                || proof.Selection.BatchId != head.HeadMessageId || proof.Selection.OwnerGeneration != head.SourceIncarnation
                || !ReadModelOwnerSelectionMetadata.IsRebuildReceipt(proof.Selection.ReceiptProjectionName))
                return Result("delivery_reconciliation_required");
            if (!await StillAdmittedAsync(snapshot).ConfigureAwait(false)) return Result("head_changed");
            if (!await transport.ReclaimReplayAsync(catalog, request, cancellationToken).ConfigureAwait(false))
                return Result("delivery_reconciliation_required");
            return Result(await StillAdmittedAsync(snapshot).ConfigureAwait(false) ? "owner_published" : "head_changed");
        }

        bool Succeeded(ProjectionDispatchResponse? response)
            => response is { Version: ProjectionDispatchProtocol.Version, Outcomes: [{ State: null, ReasonCode: null,
                Status: ProjectionDispatchStatus.Completed or ProjectionDispatchStatus.AlreadyCompleted } outcome] }
                && outcome.ProjectionType == projection;

        async Task<bool> StillAdmittedAsync(ProjectionLifecycleSnapshot expected)
        {
            ProjectionDeliveryStateReadResult current = await states.ReadAsync(identity, projection, cancellationToken).ConfigureAwait(false);
            return current.WriterProtocolV2Active && current.SourceGuard is null
                && current.Classification == ProjectionDeliveryStateClassification.Current && current.Etag == original.Etag
                && EquivalentQualification(current.State, original.State!)
                && await RouteCatalogRemoteExecution.InvokeAsync(() => source.InspectSourceProofAsync().WaitAsync(cancellationToken),
                    cancellationToken).ConfigureAwait(false) == before
                && await lifecycle.ReadSnapshotAsync(identity, projection, cancellationToken).ConfigureAwait(false) == expected
                && catalogs.Current.Entries.SingleOrDefault(entry => entry.Domain == identity.Domain
                    && entry.OrdinaryProjectionTypes.Contains(projection, StringComparer.Ordinal)) == catalog;
        }
    }
}
