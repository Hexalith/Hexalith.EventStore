# Cold replay and named delivery qualification

[EventStore Epic 8](epic-domains-can-opt-into-portable-payload-protection-post-mvp.md) · [Decision register](verified-replay-decisions.md) · [Proposed AD-37](arch-epic-post-shred-replay/arch-epic-post-shred-replay.md) · [Contract 1.0.0](arch-epic-post-shred-replay/contract.yaml)

**No qualification claimed.** This is the verification plan for the [Parties handoff](../../../../../parties/_bmad-output/initiative-parties/handoff-eventstore-post-shred-replay.md), [blocked worker story](../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam.md) and [remediation receipt](../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam-result.md). The [live queue](tickets/tickets.toml) controls order. Keep `Parties:Erasure:PostShredDeliveryQualified=false`.

## Execution order

| Story | Deliverable | Direct prerequisites |
| --- | --- | --- |
| [8.13](tickets/story-settle-the-verified-replay-scope.md) | Settle the verified replay scope | Done predecessor contracts in the story |
| [8.14](tickets/story-approve-replay-supplements-and-independent-vectors.md) | Approve replay supplements and independent vectors | 8.13 |
| [8.15](tickets/story-qualify-retained-provider-bindings.md) | Qualify retained provider bindings | 8.14, 3.17, 5.5, 5.12, 5.13 |
| [8.16](tickets/story-fence-verified-replay-storage.md) | Fence verified replay storage | 8.15, 4.11 |
| [8.17](tickets/story-inspect-protected-history-before-loss.md) | Inspect protected history before loss | 8.16 |
| [8.18](tickets/story-prepare-an-immutable-replay-cut.md) | Prepare an immutable replay cut | 8.17 |
| [8.19](tickets/story-recover-destruction-under-custody-fences.md) | Recover destruction under custody fences | 8.18 |
| [8.20](tickets/story-admit-only-verified-private-views.md) | Admit only verified private views | 8.19 |
| [8.21](tickets/story-fold-cold-commands-through-both-readers.md) | Fold cold commands through both readers | 8.20 |
| [8.22](tickets/story-commit-and-recover-cold-transitions.md) | Commit and recover cold transitions | 8.21 |
| [8.23](tickets/story-reconcile-named-history-across-key-loss.md) | Reconcile named history across key loss | 8.22 |
| [8.24](tickets/story-complete-named-delivery-by-durable-effects.md) | Complete named delivery by durable effects | 8.23 |
| [8.25](tickets/story-recover-pending-and-terminal-routes.md) | Recover pending and terminal routes | 8.24 |
| [8.26](tickets/story-promote-equivalent-verified-rebuilds.md) | Promote equivalent verified rebuilds | 8.25 |
| [8.27](tickets/story-prove-isolation-and-rollback-across-hosts.md) | Prove isolation and rollback across hosts | 8.26 |
| [8.28](tickets/story-qualify-both-paths-for-the-release-owners.md) | Qualify both paths for the release owners | 8.27, 3.18 |

Review 8.13 first. Baseline reproduction uses an isolated authorized fixture. Owners may gather evidence concurrently. Require both supplements, signatures and independent verification in 8.14 before implementation. At each subsequent checkpoint compare the packet with the exact current inputs. Require specific owner outputs in the register even where no whole-story dependency applies. Do not start a later step on partial evidence. In particular neither F2 nor F3 ships alone.

## Acceptance criteria

Case labels map to the Verification tables in the linked stories above. The primary owner collects all named contributing cases. 8.28 reruns the whole matrix on a single candidate. B includes committed Start, H is the admitted head and C is one route’s completion. Run both positive and negative variants per applicable cell.

| Handoff | Primary owner and contributing cases | Positive proof | Negative control and persisted oracle |
| --- | --- | --- | --- |
| AC1 · protection before loss | 8.17 · 15a–c, 16a–c, 17a–c, 18a | Bind actual writer, reader and projector to one scoped authority. Write serialized response, reload, inspect live | Split providers or remove provenance. Compare stored carrier, ciphertext, source, digest and untouched original. No plaintext or consumable preparation |
| AC2 · independent destruction | 8.19 · 18a–c, 19a–c, 20b | Match committed Start, positive inventory, durable Verified certificate, completed custody and fresh all-replica absence before the first deletion event exists | Substitute empty retry, requested status or lost key. Inspect quarantine, independent watermark, original tombstone and retained work. No unauthorized output |
| AC3 · immutable integrity | 8.18 · 17a–c, 18b–c, 20a, 23b–c | Verify live application digest before loss and stored commitment after. Compare both views and every source position | Alter wrapper, carrier, digest or lineage. Read identical original source, chains, checkpoints and model markers after refusal |
| AC4 · cold command | 8.22 · 21a–c, 22a–c | Authenticate and fold both cold paths, commit three transitions and poll scoped status through publication | Fail the first save, then lose the winning reply. Inspect unchanged precommit stream, one event per transition, duplicate result and drained publication |
| AC5 · production delivery | 8.24 · 23a–c, 24a–c, 25a–c, 26a–c | Real named full replay across loss, retry, owner recovery and rebuild reach the same final state | Introduce gap, sibling timeout and lost promotion reply. Inspect work, barriers, shared effects, both chains, generation and contiguous route checkpoints |
| AC6 · narrow exception | 8.27 · 15b–c, 17b, 19c, 20a–c, 21a, 27a–d | Only bound command and named delivery consume approved substitutions with separate identity custody | Exercise every excluded surface and cancellation. Compare pre/post state for no unsafe effect. Inspect cleared buffers and sanitized success and failure captures |

## Regression rows

This is the union of contract.acceptance and the design matrix. The contract assigns AC1 only to persistence. AD-37 adds cold and refusals for AC1. Run both extra checks and require explicit disposition in 8.13. No other cell is removed.

| Row · ACs | Story owner · test anchors in Server.Tests | Required experiment | Required readback including negative run |
| --- | --- | --- | --- |
| persistence · AC1 AC3 AC6 | 8.17 with 8.15–8.16, 8.27 · EventPersisterTests, InteractionProtectionPersistenceTests | Live protected creation plus retained identity and ordinary siblings on each host. Reboot and repeat omitted, nonparticipant, historical digest-less v1, legacy redacted, snapshots, custom and sealed v2 | Byte-identical saved metadata, positions, proofs, digest and no plaintext. Preserve sealed type, ciphertext digest, AAD and publication. Deny missing/disabled, split custody, mixed plaintext, pre-lost, trimmed, mixed engine, unsupported legacy and old writers before loss. Rehearse cutover refusal, downgrade and restore |
| cold · AC1 AC2 AC3 AC4 AC6 | 8.22 with 8.18–8.21 · InteractionProtectionActorRecoveryTests, DaprLogicalEventReaderTests, AggregateActorTests | Start, prepare, synthetic loss, persist proof, evict caches. Run authenticated router on unpinned and pinned histories. Interrupt first append before save, restart, retry with fresh ID after proven noncommit, duplicate winner and lose postcommit acknowledgement | No staged residue, false success, partial metadata or publication before commit. Original identity and positions survive, allocation gaps allowed. Read one event each, Completed statuses, publish recovery, external typed refusal. Wrong provider or pin yields no invocation |
| named · AC2 AC3 AC5 AC6 | 8.24 with 8.23, 8.25–8.26 · ProjectionEventWireBuilderTests, ProjectionUpdateOrchestratorTests, ProjectionDeliveryRetryWorkerTests | Checkpoint both routes live. Drive active catalog and real SDK after loss. Interrupt scheduling, ambiguous save, Retryable sibling, cap plus one, terminal repair and earlier/duplicate page deliveries | Inspect leases, lifecycle, both models, shared effects, receipt sets, pending routes and monotonic checkpoints through final sequence. Require one effective application, no premature drain and equality with ordered replay from zero |
| consistency · AC3 AC4 AC5 AC6 | 8.23 with 8.18–8.19, 8.24–8.26 · ProjectionDeliveryFingerprintTests, NamedProjectionDispatchCoordinatorTests | Race revoke with consume and expiry across restart. Crash before certificate, after model CAS, after one staged route and after selection. Exercise both codecs on all three readers at C=B, C>B and horizon ±1 | Compare original and safe chains independently at each retained overlap. Change individual inputs in 23c and mutate source after admission. Conflict preserves original row, retry, markers and checkpoints. Gap retains suffix. Lost reply recovers original identity |
| refusals · AC1 AC2 AC3 AC4 AC5 AC6 | 8.27 with 8.15–8.26 · UnreadableProtectedDataBehaviorTests plus both production paths | Run the refusal corpus below for each applicable purpose, restore transient failures, then repeat positive and privacy runs | No unsafe append, dispatch, partial batch, advance, false completion or disclosure. Read back bounded failure or cancellation, unchanged prior successes and retained work followed by convergence on repair |

## Contract ownership

Use each named case as a parameterized test with the closed [IDL](arch-epic-post-shred-replay/contract.yaml). 8.14 fixes independent expected outputs. No runtime owner can bless its own output by regenerating a fixture.

| Port and records | Owner test | Refusal or crash check |
| --- | --- | --- |
| AddVerifiedReplayV1 · Scope, Binding | 15a–c | Override descriptor or manifest, deny before use |
| InspectAsync · Cut, Field, Occurrence | 17a–c | Missing anchor or capacity leaves owner state unchanged |
| PrepareAsync · Preparation, Bridge | 18a–c | Compare exact idempotency key and conflict on changed cut. Unsettled publication blocks signing |
| ReadPreparationAsync and RevokeAsync | 19a–b | Verify Missing and Unavailable retain fences. Revoked needs custody readback. Consumed cannot be revoked |
| VerifyAsync · Certificate, CustodyReceipt, Challenge | 19a–c | Fresh independent nonce and monotonic watermark required even when a cached key works |
| BuildViewAsync · Occurrence | 20a, 20c | Change a path or either view commitment and withhold both outputs |
| AdmitAsync · Admission | 20b, 21a–c, 24a, 26a | Cross command, delivery and stage modes. No handler or store mutation on mismatch |
| DeliveryExtension and WorkExtension · RecoverAsync | 22c, 23a–c, 24a–c, 25a–c | Read exact fences, pending and terminal sets and model effects. A stale revision cannot rearm |
| GenerationSuccessor | 26a–c | Reject changed sibling inventory. Require all-reader selection and the next delivery after promotion |

## Common evidence rules

1. Start with [Server.Tests](../../../../tests/Hexalith.EventStore.Server.Tests/) and the named anchors. Add SDK, Client, Contracts, Gateway and real Dapr live-sidecar tests at their respective boundaries. Run projects individually. Require the exact approved projection commands plus full product gates. Keep test names, inputs and destructive fault points reproducible. Use separate synthetic scopes. Unit or component outcomes alone cannot clear a production gate.
2. Use a representative non-engine `json+pdenc-v1` / `parties-aes-gcm-json-fields` provider. Run both paths on the authenticated gateway, router, actor, persister, publication, real orchestrator, selected named routes, domain SDK and durable stores on the package-only host. Trace actual bindings including Builds seed and Platform extension selection. No test routing, synthetic projection input, direct domain call or manual cleanup as successful delivery. Keep Parties names, policy and stores outside EventStore implementations.
3. For each case capture owner-authorized before, fault, restart and final readbacks with expected changes and unchanged neighbors. Compare actual envelopes, actor revision, root, work, leases, delivery and model records in restricted tests. No direct SQL, arbitrary state scans or cross-store transaction. Retain sanitized outcomes and restricted evidence references per AD-12. Preserve historical failures. Run teardown and verify no residual processes or exposed material.
4. Treat the [contract](arch-epic-post-shred-replay/contract.yaml) records, ports, failures, transport, limits and all state transitions as part of the named story tests. Exercise exact valid inputs, each forbidden mutation and cancellation at every port. No bypass of smaller inherited limits.

### Refusal corpus and telemetry

| Inject | Required disposition |
| --- | --- |
| Missing key v1 with v2 readable, ambiguous, revoked or invalidated key, surviving cache | Ordinary typed unreadable including KeyInvalidatedOrDeleted where applicable. No inference of destruction |
| Denial, outage, opaque operation, malformed metadata, unknown version, wrapper mismatch | ProviderDenied, ProviderUnavailable, ProviderOpaqueUnsupportedOperation, MalformedMetadata, UnknownMetadataVersion, BytesMetadataMismatch respectively |
| Tampering, bad digest, missing, stale or wrong proof, forged redaction or sealed bit, invalidated or recreated custody, empty unlinked inventory | Refuse before consumption or output. ConsistencyMismatch for proof or digest mismatch. Quarantine ambiguity. Preserve 19c and 23c conflict semantics |
| Wrong tenant, domain, aggregate, generation, workflow, purpose, route, command, actor or workload | No lookup or existence disclosure on authorization failure. Require one invariant-lowercase canonical tenant and grant. Reject duplicates, whitespace, invalid grammar and reserved system. Verify cross-tenant state, topic and cache isolation |
| Indeterminate, transient dependency or cancellation | Retain and reconcile. Propagate OperationCanceledException. Reissue expired proofs only for unchanged facts. No later handler on cancellation |

Seed IDs, reversible labels, secrets, credentials, protected/plain bytes, key material, hashes, signatures and distinctive exception strings. Capture URLs, sidecar access, automatic spans, baggage, logs, metrics labels, health, errors, traces, retries and dead letters on success and failure. Require only bounded codes, counts and sequence numbers. Keep attributable audit and routable state restricted. Fix or suppress raw publisher and orchestrator scope at source. Require Parties provider, breaker and key metric fixes or equivalent proven suppression. Preserve JWT fingerprints, production algorithm restrictions, secret injection rules, default-deny OpenBao access and health probes from R2–R5 and R11.

### Work and loss measurements

- **8.14 sets, 8.17 reserves, 8.23 measures, 8.28 repeats.** Test each ceiling and one above. Limit H to 10,000, each source pass, decoded wire array and preparation to 67,108,864 bytes each, each page to 256 events and 2,097,152 bytes, chunks to 1,048,576 bytes. Limit the entire route row including extensions and long IDs to min(4194304, 16384 + 80H + 512 min(H,R)) bytes. R defaults to 256, maximum 4096. Reserve all remaining appends and bytes before freeze. Refuse overflow before consumption or effects.
- Current allows 11 logical reads and S(H,R)+114688 body cap plus only the proposed single ≤4096-byte signed epoch/watermark observation. No event reads or writes. Measure changed epoch separately. Maximum two source passes per preparation, three per route attempt. Count Q packed pages, H returned, ≤Q−1 lookaheads per pass without lookahead decryption. Account separately for stored, lookahead, wire and proof bytes, both hashes, provider calls, evidence checks, CAS attempts and durable effects.
- Retain 6.4 W0 current and empty, W1 tail, W2 pages, W3 boundaries, W4 bytes and shared shards, W5 fallback and W6 two-host failures outside enrollment. Separate row CAS budget A default 8/max 32, scheduler CAS 5 and observed activations N=8 then 9. Charge each retry independently.
- **8.28 requires SM10 and SM12 at 100% within scope.** Inventory every protected operation per host, including anonymous and forged-flag denial and enumerated probe exceptions. Require owner-store assertions in every integration and higher-tier case. No counts-only claim.

| SM11 production fault | Responsible story | Prevention to read back |
| --- | --- | --- |
| Staged flush loss | 8.22 | Fail save, then force later flush. No phantom append, checkpoint or publication |
| Stale pipeline | 8.22 | Resume with changed message, causation or type. No downstream execution or status overwrite |
| Append race | 8.16 and 8.22 | Two writers and raw sidecar challenge. Single immutable winner and revision increment |
| Committed but unpublished | 8.22 | Restart after commit before send. Recover original indexed range across TTL through success or proved terminal disposition |
| Duplicate effects | 8.22, 8.24–8.25 | Race reservation, execution, expiry at equality, atomic tombstone compaction, restart and recovery across hosts. No fresh execution for consumed, corrupt, expired, conflicting or unsafe legacy records. Exactly one durable application |

## Validation record

On 2026-12-27 the initiative and all nine epics passed BMad status and trace checks. The 166-ticket dependency graph was acyclic. The 16 new entries matched their leaf files and linked sources. The review covered all 20 contract cells and two additional AC1 cells. Independent review tightened the host and storage handoffs, limited recovery disclosure to authorized references and phase, and added sibling concurrency plus delivery after promotion. These are planning checks. No runtime test, approval or qualification result follows.

## Release and consumer handoff

For each AC and regression row, 8.28 returns exact source SHA, run and host identity, commands, package versions, hashes, provenance, before/after failures and outcomes, executed/pass/fail/skip counts, sanitized owner readbacks, teardown, format and registration guidance, preflight, rollback limits and open actions. Require zero skipped acceptance cases. A candidate remains unpublished. Release owners separately identify consumable Contracts, Server, Gateway, Client, DomainService and every affected SDK artifact by governed publication readback. Require 3.18 baselines, manifest agreement, 3.19 authority and applicable 3.21 runtime evidence before release. No authorization is granted here.

1. Builds verifies the exact catalog and gateway seed. CiCd delivers the approved Builds tag and gitlink through its managed process. No module-side overrides.
2. Platform verifies actual host, identityNeeds, PlatformLocalRealm, PlatformDaprBindings, custody and proof provisioning. Test AllowedDomains:parties=party and BoundStreamRead:PublicKeys:parties with permitted and denied submit/status calls. Keep all 13 Parties inbound routes unchanged. Production grants remain separate.
3. Parties verifies catalog, SDK, CLI, running binaries, revisions and provider binding. Any Parties gitlink change needs separate authorization, validated-advance and its gitlink-rc-gate. Parties proves historical reconciliation or zero pending before rollout, independent KMS and replica evidence, safe adapter mapping and real Memories reachability. Preserve all 12 requirements, 21 fixes and the refusal fixture. Retain the provider logging and tenant-meter deferrals as unresolved until verified safe, keep folded snapshots off and require zero pending or separately authorized historical backfill before rollout.
4. Parties owns REQ-12 in Hexalith.Parties.Platform.IntegrationTests. Use two synthetic parties on the real topology. Verify pre-erasure Detail, Index and Search. With positive isolated grace prove no deletion, cancellation-first Active and readable after restart, intact key and cleared work. Exercise both deadline orderings including start-wins rejection with PartyErasureInProgress and “Deletion has already begun and cannot be cancelled.”
5. Submit one EraseParty for the other. Require ErasePartyRequested, BeginPartyErasure → PartyErasureStarted and matching Completed, preparation, one physical deletion and durable Verified certificate. Fail the first key-deleted append before save. Stop host one, inspect retained lease and no early retry. After expiry use fresh ULID on proved noncommit, reuse certificate and prohibit another deletion including manual retry.
6. Require MarkPartyEncryptionKeyDeleted → PartyEncryptionKeyDeleted, then durable Complete report with sdk-read-models, projection-cache and memories-search all Cleaned. Partial cleanup withholds both later commands. Require MarkErasureVerified → ErasureVerified and CompletePartyErasure → PartyErased. Read one commit and Completed per transition. Repeat failures at each append and restart after Begin, certificate, partial cleanup and verification. Status follows committed events only.
7. Read party-detail and party-index through final sequence, Erased status, redacted Detail tombstone, denied GetParty, absent Index/Search, drained retries and cleared two-tier worklist and tenant pointer across restart. Prove sequence high-water, two-slot Detail/Processing, inline and bucketed retention, search hash reconciliation, pure rebuild, unaffected neighbors, UI/catalog and numeric status parity including 6. Keep overdue count and age monitoring, Degraded health on overdue work or missing credentials and unchanged readiness.
8. Parties reruns original Release build, unit, contract, projection, UI and integration suites and declaration guards, records exact live proof and teardown, obtains fresh independent `bmad-code-review high` review of all requirements, fixes, deferrals and live evidence and explicit owner acceptance. Keep Story #9 blocked throughout this replan.
