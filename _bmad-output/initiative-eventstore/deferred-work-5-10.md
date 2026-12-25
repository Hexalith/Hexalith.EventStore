# Story 5.10 deferred work

These findings concern separate changes included in the review on 2026-12-25. The realm admission files were still being edited in the shared checkout.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-reserved-system-tenant-provisioning-guard-result.md`
  summary: Check the lower bound used by the concurrent run lifecycle reader.
  evidence: The reviewed RealmAdmission.ReadNativeSourceBatchAsync call starts at 1. AggregateActor.SourceProof increments before reading, so the two-event check cannot see sequence 1.
- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-reserved-system-tenant-provisioning-guard-result.md`
  summary: Verify the producer for the concurrent realm admission projection before enabling the profile.
  evidence: The reviewed host registered RealmAdmissionProjection at position −1 without a Rebuild or Apply caller. Configured human admission requires a current grant.
- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-reserved-system-tenant-provisioning-guard-result.md`
  summary: Verify workload successor recovery between event persistence and the terminal receipt.
  evidence: AggregateActor checks the predecessor sequence before loading the EventsStored checkpoint on a successor receipt miss. The event batch already advanced the sequence.
- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-reserved-system-tenant-provisioning-guard-result.md`
  summary: Check the workload retry refusal against the projection activation ledger.
  evidence: SubmitCommandHandler calls EnsureAsync before routing a retry. DaprProjectionActivationOutbox advances the revision before the actor can refuse mismatched evidence.
- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-reserved-system-tenant-provisioning-guard-result.md`
  summary: Separate the workload retry types under the one-type-per-file rule.
  evidence: WorkloadRetryExtensions.cs also declares WorkloadRetryOutcome and WorkloadRetry.cs contains UnavailableResult.
