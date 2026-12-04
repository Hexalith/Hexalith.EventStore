---
created: 2026-07-15
story_id: '1.20'
story_key: 1-20-owner-approved-parity-closure-and-runtime-pin
status: done
baseline_revision: 26842d284f2da91399b7891bf7b5880ce2f6b561
followup_review_recommended: true
supersedes: 1-15-owner-approved-parity-closure-and-runtime-pin.md
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 20
type: feature
v6_key: 1-20-owner-approved-parity-closure-and-runtime-pin
---

# Story 1.20: Owner-Approved Parity Closure And Runtime Pin

Status: done

## Reissue Decision

This is the active identity for the unstarted historical Story 1.15. The earlier file
retains its discovery notes. Execution must re-read current status and evidence rather
than treating story creation as owner approval.

## Acceptance Boundary

1. Stories 1.14-1.19 are complete and reviewed, Story 1.2 platform provenance is
   complete before lifecycle/provenance evidence is accepted, and Story 1.16 additionally
   has a dated follow-up-review disposition tied to the candidate runtime. Its historical
   `spec-1-11...` filename does not weaken active identity 1.16.
2. Every parity capability is classified `available` or the packet remains `still blocked`;
   no partial consumer migration is authorized.
3. Evidence records source/test paths, exact commands, persisted read-back, environment,
   limitations, and rollback guidance; mock-only or HTTP-only proof cannot close a row.
4. A named EventStore owner reviews the completed exact-SHA evidence and records approval,
   date, durable source, accepted scope, limitations, and migration decision.
5. Before a runtime SHA is selected, the committed candidate satisfies architecture AD-11,
   including SDK `10.0.302`, ASP.NET `10.0.10`, and an installed
   `Microsoft.NETCore.App` `10.0.10` runtime, or a later replacement documented with
   the named architecture owner, approval date, durable source, rationale and exact
   candidate/toolchain/ASP.NET/runtime scope, and an unexpired `expires_at` value. The executable
   readiness preflight rejects a mismatched exact baseline and any missing, blank,
   malformed, expired, or out-of-scope replacement record before candidate gates. Any
   required pin correction belongs to scoped build/release corrective work, not this
   evidence-only story.
6. The selected candidate is tested from a clean detached checkout. The same 40-hex commit
   is present before and after every production-path, package, and container gate.
7. `tested_runtime_sha` identifies the unchanged runtime commit and equals A's
   `candidate_source_sha`; that real commit is the sole direct parent of evidence commit A,
   whose changed paths are restricted to `_bmad-output/`. Final durable approvals precede A,
   which records the results, hybrid evidence manifest/raw-bundle pins, artifact identities,
   and approval references while keeping
   `documentation_commit_sha: null` and all decision/migration guards blocked. Pointer-only
   commit B, whose direct parent is A, changes only `documentation_commit_sha` to A's 40-hex
   SHA. The field never identifies B, so neither commit self-references. Authorizing commit C
   is B's direct child and may change only the verified packet decision/migration fields plus
   the story status and exact sprint status/date/blocker-comment reconciliation after every A
   identity, prerequisite, and approval is revalidated.
8. Under AD-22, the packet separately pins the exact EventStore source SHA; all 14 NuGet
   package IDs, one exact version, and SHA-256 per package; and the container repository,
   immutable digest whose value equals the raw-manifest SHA-256, exact `linux/amd64` and
   `linux/arm64` platform set, and provenance mapping to the tested runtime SHA. Consumer
   repositories verify both gitlink and checkout against the approved source SHA, or those
   exact package/container identities when that is the approved consumption mode.
9. Story 1.16 follow-up review and the final Story 1.20 packet each receive the required
   named review. External container publication requires a durable release-owner authority
   record created before the registry operation and naming the owner, date, durable source,
   rationale, exact repository/tag/source-SHA scope, and an unexpired `expires_at` value.
   The record is copied and hashed, then revalidated at a fresh action timestamp immediately
   before publication after the candidate HEAD and source cleanliness are rechecked. Ignored
   inputs are limited to generated `bin`/`obj`; the authority record, action time, hashes, and
   actual publish properties are bound into provenance. Missing, blank, malformed, expired,
   or out-of-scope authority is rejected. This
   evidence-integrity preflight neither grants human authority nor replaces registry access
   control. After all evidence exists, the distinct release-owner disposition and named
   EventStore-owner approval must exist durably before evidence commit A.
10. Any unresolved prerequisite, security baseline, review, runtime identity,
    production-path result, package/container pin, publication authority, owner decision,
    evidence commit A, valid pointer-only commit B, or valid authorizing commit C keeps
    `final_decision: still blocked`, `authorize_consumer_migration: false`, `status: blocked`,
    Story 1.20 non-`done`, and Epic 1 `in-progress`.

Produces: `1-20-owner-approved-parity-closure-proof-packet.md`.

## Closure Execution Order

1. Preserve the verified lifecycle-cleanup and AD-11 corrections in the candidate lineage.
2. Complete Story 2.7's pre-authorization correction for stale sample registrations and the
   source-topology query-provenance gate, without changing consumer dependency identities.
3. Select the resulting clean committed runtime SHA.
4. Run and disposition Story 1.16 follow-up review against that SHA.
5. Run all detached exact-SHA persisted production-path gates.
6. Build and hash the exact 14-package inventory.
7. Recheck the candidate HEAD and clean tracked/untracked source, allowing ignored inputs only
   under generated `bin`/`obj`; at a fresh action timestamp revalidate a durable release-owner
   authority record naming the owner, date, source, rationale, exact repository/tag/source-SHA
   scope, and `expires_at` value. Reject missing, blank, malformed, expired, out-of-scope, or
   dirty input before publication. Pin the raw manifest hash to the immutable digest and require
   exactly `linux/amd64` and `linux/arm64` before accepting container inspection evidence.
8. After all results exist, obtain the named EventStore-owner proof approval and the
   release-owner's distinct final disposition in durable external sources.
9. Upload the raw logs to immutable external storage, commit the critical identity/provenance
   manifest under `_bmad-output`, and bind both by URL and SHA-256. Create evidence commit A
   recording those pins, results, artifact identities, and approval references while preserving
   `documentation_commit_sha: null`, `final_decision: still blocked`, and
   `authorize_consumer_migration: false`.
10. Create direct-child pointer-only commit B changing only `documentation_commit_sha` to
    A's 40-hex SHA. Verify A is a single-parent evidence-only child of its equal
    candidate/tested-runtime identity and verify B's one-field diff.
11. Create authorizing commit C as B's direct child. Permit only the exact packet
    decision/migration changes, Story 1.20/Epic 1 status transition, non-regressing tracker date,
    and replacement of the exact fail-closed blocker-comment block with the verified closure
    statement; preserve file modes and revalidate every A prerequisite, evidence, package,
    container, capability-row, and durable approval identity. Until C passes, retain
    `status: blocked` and the current sprint/Epic states.

## Current Sprint-Change Proposal Implementation File Inventory

This inventory describes the current Story 1.16/1.20 proposal implementation. It is
separate from the historical Auto Run `Files changed` list and Dev Agent `File List` below.

| File | Current proposal action |
| --- | --- |
| `1-20-owner-approved-parity-closure-proof-packet.md` | Preserve failed-run evidence and guards; add the observed audit, executable AD-11 gate, hybrid durable-evidence retention, the non-self-referential A/B/C authorization protocol, and the fail-closed publication-authority evidence procedure. |
| `1-20-owner-approved-parity-closure-and-runtime-pin.md` | Record acceptance, authority, commit sequencing, current inventory, and blocked closure order. |
| `deferred-work.md` | Reconcile lifecycle and AD-11 as implementation-complete/evidence-confirmed and record Story 2.7's source-topology provenance blocker without duplication. |
| `sprint-status.yaml` | Preserve the approved Story 1.20 blocker comments and `in-progress` statuses; refresh `last_updated`. |
| `spec-1-11-complete-projection-freshness-lifecycle.md` | Verify only; retain `followup_review_recommended: true` with no disposition edit. |
| `epic-1-context.md` | Restore canonical endpoints and retain durable behavior, release, and compatibility constraints. |
| `spec-1-16-1-20-sprint-change-proposal.md` | Track this implementation and verification; preserve the frozen approval block unchanged. |

Concurrent runtime, test, branch, submodule, Parties, and persisted-data work is excluded
from this proposal inventory and remains owned by its existing changes.

## Review Triage Log

### Review Findings

#### 2026-07-23 — Focused code review: proof harness and runtime prerequisites

- [x] [Review][Patch] [high] Reconcile the proof packet with the committed `440ff4cb...` exact-SHA run, its 22/23 passing lanes, package evidence, and integration limitation [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:44]
- [x] [Review][Patch] [high] Reject configuration-backed idempotency digest keys outside local development and test environments [src/Hexalith.EventStore.Server/Configuration/ValidateIdempotencyAdmissionOptions.cs:36]
- [x] [Review][Patch] [high] Reserve the Dapr secret map's `generation` field so it cannot also be selected as an active or reader digest-key version [src/Hexalith.EventStore.Server/Configuration/ValidateIdempotencyAdmissionOptions.cs:28]
- [x] [Review][Patch] [high] Propagate the aggregate command's caller cancellation token into domain-service invocation [src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:513]
- [x] [Review][Patch] [medium] Bound domain-service registration resolution as part of the configured invocation operation instead of starting the timeout only after resolution [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:69]
- [x] [Review][Patch] [high] Detect conflicting reserved Dapr application IDs throughout the exact gate rather than only once before the long-running lanes [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:899]
- [x] [Review][Patch] [high] Make the mandatory full integration lane suite-safe when Aspire stops actor-hosting resources instead of allowing the DCP stop failure to wedge the remaining collection [tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractTestFixture.cs:132]
- [x] [Review][Patch] [high] Make writer-protocol marker isolation and restoration atomic so a concurrent topology at the same source commit cannot have its state overwritten [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:401]
- [x] [Review][Patch] [medium] Clean up partial replica host or sidecar initialization and retry only when both replica components are healthy [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs:303]
- [x] [Review][Patch] [medium] Require every non-marker health result to be exactly `Healthy` before the disposable writer-protocol cutover proceeds [tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolCutoverPolicy.cs:37]
- [x] [Review][Patch] [medium] Bind the tenant-bootstrap terminal status to the persisted event's correlation ID and expected aggregate identity [tests/Hexalith.EventStore.IntegrationTests/ContractTests/TenantBootstrapHealthTests.cs:133]
- [x] [Review][Patch] [medium] Add host-start regression cases for malformed Base64 and decoded digest keys shorter than 32 bytes [tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs:240]
- [x] [Review][Patch] [medium] Exercise the completion command's real command-dispatch and process-output path instead of testing only the writer-injected helper [tests/Hexalith.EventStore.Admin.Cli.Tests/Commands/Config/ConfigCompletionCommandTests.cs:83]
- [x] [Review][Patch] [low] Reconcile stale completion notes that still call the hot-reload and Docker/Dapr corrections uncommitted before recording their committed candidate runs [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-owner-approved-parity-closure-and-runtime-pin-plan.md:769]

Applied and focused-verified on 2026-07-23: all 14 review patches are resolved. Server-focused
tests passed 148/148, Admin CLI completion tests 11/11, cutover-policy tests 15/15, proof-packet
integrity tests 3/3, and package-mode Integration plus LiveSidecar builds completed with zero
warnings/errors. The previously wedging source-mode Tier-3 query-provenance method passed 1/1 on
the corrected stop/restart fixture and left no running Aspire or Dapr application. These working-tree
results remove the reviewed implementation blockers but do not create a clean exact runtime SHA,
immutable evidence, named owner approval, or migration authority; story status therefore remains
`blocked` and sprint tracking remains `in-progress`.

#### 2026-07-22 — Code review chunk 1: production runtime and unit tests

- [x] [Review][Patch] [high] Preserve the public `DaprDomainServiceInvoker` constructor contract when injecting `TimeProvider` [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:21]
- [x] [Review][Patch] [medium] Configure the named domain-service client's infinite timeout during registration instead of mutating each factory-created client [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:73]
- [x] [Review][Patch] [low] Reconcile `DomainServiceException` documentation with invocation failures and document the new internal constructor [src/Hexalith.EventStore.Server/DomainServices/DomainServiceException.cs:3]
- [x] [Review][Patch] [medium] Resolve and exercise both digest-key provider branches through the `AddEventStoreServer` service graph [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:39]
- [x] [Review][Patch] [medium] Verify the four idempotency actor registrations and their stable actor type names [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:204]
- [x] [Review][Patch] [medium] Prove the invoker requests exactly the dedicated no-retry HTTP client [tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprDomainServiceInvokerTests.cs:143]
- [x] [Review][Patch] [low] Bind host-startup timeout assertions to `DomainServiceOptions` and the expected validation failure [tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs:97]
- [x] [Review][Patch] [low] Move `NoOpProjectionActivationOutbox` to its own source file to preserve the one-type-per-file rule [src/Hexalith.EventStore.Testing/Fakes/TestServiceOverrides.cs:51]
- [x] [Review][Patch] [medium] Register the built-in idempotency admission validator additively so a consumer validator cannot replace it [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:102]
- [x] [Review][Patch] [medium] Reject undefined `DigestKeySource` values during startup validation [src/Hexalith.EventStore.Server/Configuration/ValidateIdempotencyAdmissionOptions.cs:31]
- [x] [Review][Patch] [medium] Fail deterministically when direct invoker construction supplies an unsupported invocation timeout [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:62]
- [x] [Review][Patch] [medium] Pin the named HTTP client's infinite timeout with a regression test covering accepted long invocation windows [tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs:158]
- [x] [Review][Patch] [medium] Prove invalid idempotency admission configuration fails through `AddEventStoreServer` at host startup [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:103]
- [x] [Review][Patch] [medium] Assert event 3004 and its timeout-classification fields for configured and upstream cancellations [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:226]
- [x] [Review][Defer] [medium] Validate pre-existing `MaxEventsPerResult` and `MaxEventSizeBytes` bounds during startup [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:107] — deferred, pre-existing

Applied and verified all 14 patch findings on 2026-07-23. The pre-existing response-limit
validation gap remains owned by the deferred-work ledger. Story status remains `blocked`
because the acceptance boundary's external exact-SHA and owner-approval gates remain open.

#### 2026-07-22 — Follow-up adversarial review of the hot-reload readiness correction

- [x] [Review][Patch] [high] Bind the retained corrective-run claims to the fresh explicit three-method-plus-class rerun commands, XML/log timestamps, result locations, and SHA-256 digests under `/tmp/story-1-20-code-review-final-evidence-20260722` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:5562]
- [x] [Review][Patch] [medium] Treat valid non-object JSON and non-string `errorCode` values as unrecognized Dapr responses instead of throwing `InvalidOperationException` [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:101]
- [x] [Review][Patch] [low] Catch the documented `OperationCanceledException` family for internally bounded HTTP cancellation so timeout failures retain the readiness helper's diagnostics [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:74]
- [x] [Review][Patch] [medium] Preserve the last unexpected response body or Dapr error code in readiness-timeout diagnostics instead of reporting only HTTP 500 [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:91]
- [x] [Review][Patch] [medium] Give the outer hot-reload operation a budget greater than the newly possible stop-readiness plus Aspire-health plus start-readiness waits [tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs:24]
- [x] [Review][Patch] [medium] Add deterministic coverage for wrong status, malformed/non-object JSON, non-string/wrong `errorCode`, timeout, and parent-cancellation branches in the new readiness state machine [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbeTests.cs:11]
- [x] [Review][Patch] [low] Repair the completed-review traceability links and narrow the false claim of app-id independence to the fixed `sample` AppHost topology actually probed [tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs:239]
- [x] [Review][Patch] [medium] Consolidate the duplicate Tier-3 CI defer into the original deferred-work item and reconcile that item's obsolete shared-fixture, two-test, and unresolved-DCP-stop description [_bmad-output/implementation-artifacts/deferred-work.md:114]
- [x] [Review][Defer] [high] Tier-3 hot-reload readiness still has no PR/push workflow that executes the changed stop/restart path [.github/workflows/integration.yml:87] — deferred, pre-existing; owned by the dedicated Aspire-in-CI follow-up

#### 2026-07-22 — Code review of hot-reload readiness correction

- [x] [Review][Patch] Require the exact HTTP 500 Dapr `ERR_DIRECT_INVOKE` object/string response instead of accepting every non-success response [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:101]
- [x] [Review][Patch] Use a side-effect-free operational-index request with an empty domain filter while explicitly retaining the AppHost's fixed `sample` Dapr target [tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs:248]
- [x] [Review][Patch] Use repository-required `ConfigureAwait(false)` in the non-test readiness helper and its callers [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:55]
- [x] [Review][Patch] Keep timeout diagnostics bound to the most recent response or transport failure [tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs:45]
- [x] [Review][Patch] Refresh the proof-packet frontmatter update timestamp for the 2026-07-22 audit entry [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:6]
- [x] [Review][Defer] Tier-3 hot-reload readiness remains outside PR/push CI [.github/workflows/integration.yml:87] — deferred, pre-existing; the dedicated Aspire-in-CI follow-up and existing HotReload deferred-work entry retain ownership

#### 2026-07-21 — Code review of landed corrective commit `bccc2560`

- [x] [Review][Patch] Production resilience timeouts override the configured domain-service invocation timeout [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:56]
- [x] [Review][Patch] The disposable security topology reuses and leaves behind a store-global writer-protocol marker [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:269]
- [x] [Review][Patch] The claimed conflict-status persistence proof still reads only an in-memory fake instead of persisted DAPR state [tests/Hexalith.EventStore.IntegrationTests/EventStore/ConcurrencyConflictIntegrationTests.cs:106]
- [x] [Review][Patch] The tenant-bootstrap test proves event persistence but not the hosted service's terminal success outcome [tests/Hexalith.EventStore.IntegrationTests/ContractTests/TenantBootstrapHealthTests.cs:71]
- [x] [Review][Patch] The timeout regression test bypasses the production resilience pipeline and relies on a flaky wall-clock ceiling [tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprDomainServiceInvokerTests.cs:123]
- [x] [Review][Patch] Eager startup validation and the accepted one-second timeout boundary are not pinned by host-level tests [tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs:78]
- [x] [Review][Patch] Unsafe command-POST retry suppression has no deterministic attempt-count verification [tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractTestFixture.cs:90]
- [x] [Review][Patch] Writer-protocol retries for 408, 429, and 5xx activation responses have no deterministic coverage [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:316]
- [x] [Review][Patch] Newly added integration-test awaits omit the repository-required `ConfigureAwait(false)` [tests/Hexalith.EventStore.IntegrationTests/ContractTests/TenantBootstrapHealthTests.cs:46]
- [x] [Review][Patch] New domain-service cancellation telemetry bypasses the required source-generated logging pattern [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:82]

#### 2026-07-19 — Exact-SHA execution corrections

- [x] [Review][Patch] [high] Add the tracked executable provider adapter required by the hybrid
  durable-evidence gate; the reviewed packet referenced
  `tools/evidence-provider-adapters/<id>.sh`, but no adapter existed on `main`. Added the
  authenticated, exact-version Azure immutable-blob adapter and its Contracts test in PR #301.
- [x] [Review][Patch] [high] Read xUnit v3 counters from the single `<assembly>` summary rather
  than the counter-less `<assemblies>` document root. The first isolated exact-SHA run passed
  its first filtered test 8/8 but the obsolete root-counter parser rejected it as zero tests;
  both the runtime gate and committed A/B/C recheck now validate the real schema, including
  `not-run`, child-result totals, and optional aggregate-counter reconciliation. A Contracts
  regression test extracts and executes the packet function against valid and adversarial XML.
- [x] [Review][Patch] [high] Scope the persisted retry-ledger convergence assertion to the
  aggregate's work item instead of requiring the entire 64-way shared shard to be empty. The
  exact-SHA delivery run landed on a shard containing legitimate terminal work from another
  aggregate, so the prior global-empty assertion failed after its own retry had converged. The
  live regression now deterministically co-locates unrelated terminal work and proves that only
  the completed aggregate's item is removed.
- [x] [Review][Patch] [high] Restore the release execution identity invariant after the root
  `Hexalith.Builds` submodule advanced to `ffa1662829b28d1d90554980c87f23bd9d4e25e7` while the
  reusable release workflow remained pinned to its previous commit. The caller and its explicit
  `builds-execution-sha` input now match the root-declared dependency exactly.
- [x] [Review][Patch] [high] Isolate every live-sidecar fixture run behind a unique Dapr app ID
  instead of killing every local sidecar whose command line contains `eventstore`. The exact gate
  now also rejects conflicting topology app IDs before executing, so it cannot disrupt or share
  stale service registrations with another Aspire session.
- [x] [Review][Patch] [high] Bound each query-provenance projection probe to five seconds inside
  its 45-second convergence window. A single resilient request previously inherited a 60-second
  `HttpClient.Timeout` and could overrun the entire poll without retaining the last actor response.
- [x] [Review][Patch] [high] Isolate Admin CLI completion-command output behind injected writers
  and make the existing `ConsoleTests` collection non-parallel with every other collection. The
  exact PR gate exposed concurrent process-wide `Console.Out` mutation; before the fix, repeated
  full-project runs reported inconsistent totals and corrupt durations. After the fix, 20
  consecutive runs passed exactly 342 of 342 tests with stable one-second durations.
- [x] [Review][Patch] [high] Make the Sample Blazor UI compile under the exact AD-11 SDK when
  Fluent components occur inside Razor control-flow blocks. Candidate `15f79b58...` stopped with
  94 Razor/C# diagnostics before any package or container publication. Namespace-qualifying the
  nested Fluent tags and expressing the top-level notification through `Visible` removes the
  ambiguous markup transition; a fresh Release build and all 117 Sample tests pass.

#### 2026-07-19 — Code review: uncommitted Story 1.20 hardening

- [x] [Review][Patch] [high] Implement a trustworthy, version-bound WORM proof contract through a
  verified provider adapter — The owner selected an allowlisted provider adapter that validates
  canonical provider API metadata and retrieves the exact object version; self-declared JSON from
  an arbitrary HTTPS URL is not sufficient.
- [x] [Review][Patch] [high] Require raw evidence to remain under locked retention for at least
  seven years after authorization — The owner selected a seven-year minimum; the current
  `retention_until > checked_at` comparison permits evidence to become mutable immediately after
  authorization.
- [x] [Review][Patch] [high] Enforce current-authority supersession semantics for authorizing C —
  The owner selected a rule under which an older C remains valid only while current `origin/main`
  retains its exact authorization identities; changing them requires a new valid C or an explicit
  revocation record.
- [x] [Review][Patch] [high] Make authorizing commit C semantically verifiable before it lands on
  `origin/main`, while retaining a post-merge official-main reachability gate
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2551]
- [x] [Review][Patch] [medium] Reject unapproved extra files in evidence commit A and extra logs in
  the raw bundle by comparing both complete inventories with their exact allowlists
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2043]
- [x] [Review][Patch] [high] Bind every mandatory evidence name to an independently fixed assembly,
  selector kind, and selector instead of trusting `test-evidence-identities.tsv` to define its own
  expected tuples
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2973]
- [x] [Review][Patch] [high] Prove full-assembly runs are complete and contain only the expected
  assembly by retaining a complete method list and comparing it with every executed XML case
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2992]
- [x] [Review][Patch] [high] Reconcile xUnit root counters and child test results, requiring zero
  failed, error, not-run, or unexpected skipped cases. The only exceptions are the exact committed
  126-case deferred red-phase inventories across six full-assembly lanes for DW1, DW2, DW4, DW5,
  DW6, and DW9; any identity, reason, digest, assembly, count, or evidence-name drift fails closed
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:738]
- [x] [Review][Patch] [high] Revalidate prerequisite review/provenance evidence from the committed
  story artifacts instead of accepting only seven mutable `done` tracker strings
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3882]
- [x] [Review][Patch] [high] Require every cross-cutting release-gate result cell to equal `PASS`
  exactly rather than accepting arbitrary `PASS...` prefixes
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3774]
- [x] [Review][Patch] [high] Re-evaluate AD-11 package pins under the actual Debug/source and
  Release/package project properties so conditional pins cannot escape the synthetic empty-global
  evaluator
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3065]
- [x] [Review][Patch] [high] Replace the marker-only proposal verifier and its early `exit 0` with
  reachable behavioral mutation fixtures for ancestry, xUnit identity/skip handling, WORM
  enforcement, and both platform smokes
  [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:773]
- [x] [Review][Patch] [high] Populate Story 1.16 `findings_and_resolutions` from an explicit reviewed
  field instead of duplicating `scope.summary` under a stronger label
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3389]
- [x] [Review][Patch] [medium] Make the live Story 1.16 disposition update atomic and retry-safe so
  concurrent edits cannot be overwritten and a later gate failure cannot strand an ambiguous
  partial mutation
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2185]
- [x] [Review][Patch] [high] Preserve or explicitly reject every section after `## Final Decision`
  instead of letting commit C silently delete an arbitrary packet tail
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3976]
- [x] [Review][Patch] [medium] Treat failed container cleanup as a gate failure and install an EXIT
  trap so successful platform smokes cannot leave proof containers running
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1723]

Applied and verified on 2026-07-19: all 16 findings (13 high, 3 medium) are patched. The
packet now uses a committed version-bound provider adapter and seven-year post-authorization
WORM retention, exact evidence/test/prerequisite contracts, two-phase current-authority
verification, atomic Story 1.16 reconciliation, tail-preserving C reconstruction, and
cleanup-gated two-platform smokes. All 23 packet Bash blocks parse; all 11 proposal verification
blocks pass, including reachable negative mutation fixtures; and `git diff --check` passes.
Story 1.20 remains fail-closed because no actual exact-SHA evidence, release identities, durable
owner approvals, or authorizing A/B/C chain exists yet.

#### 2026-07-19 — Code review chunk 1: proof packet

- [x] [Review][Patch] [high] Require the runtime and A/B/C authorization chain to be reachable from freshly fetched `origin/main` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:237]
- [x] [Review][Patch] [high] Initially required `skipped == 0` for every filtered and full xUnit
  result credited toward closure; the 2026-07-19 execution later narrowed this to zero unexpected
  skips so every separately frozen deferred red-phase inventory remains enforceable without
  authorizing DW1, DW2, DW4, DW5, DW6, or DW9 implementation
  [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:713]
- [x] [Review][Patch] [high] Restrict evidence commit A to the packet, the exact evidence directory, and a deterministic Story 1.16 disposition transform [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2478]
- [x] [Review][Patch] [high] Require provider-neutral WORM evidence for the raw bundle: URL, object version, retention deadline, immutable-policy proof, and SHA-256 [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1955]
- [x] [Review][Patch] [high] Start and health-check the digest-pinned image on both approved platforms, allowing emulation when native hardware is unavailable [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3713]

- [x] [Review][Patch] [high] Correct the nonexistent Story 2.7 SHA and reconcile the contradictory readiness results [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:51]
- [x] [Review][Patch] [high] Generate `raw-evidence-files.txt` without including the manifest itself so the mandated bundle can pass both verifiers [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1925]
- [x] [Review][Patch] [high] Execute the complete mandatory `Hexalith.EventStore.IntegrationTests` assembly, not only one provenance class [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1392]
- [x] [Review][Patch] [high] Bind every result filename and method list to its expected assembly, class, method, and executed XML cases [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2675]
- [x] [Review][Patch] [high] Revalidate Stories 1.2 and 1.14–1.19 completion and review prerequisites before commit C can authorize migration [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2313]
- [x] [Review][Patch] [high] Re-derive AD-11 SDK, ASP.NET, and runtime pins from the tested candidate instead of trusting self-reported evidence JSON [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2713]
- [x] [Review][Patch] [high] Capture and validate publication-authority expiry after final identity and cleanliness checks at the actual action time [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1705]
- [x] [Review][Patch] [high] Make authorizing commit C reconcile every blocking decision narrative, not only five exact markers [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3393]
- [x] [Review][Patch] [high] Require every cross-cutting release gate row to be exactly complete and passing before authorization [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3214]
- [x] [Review][Patch] [high] Propagate `git status` command failures instead of treating empty failed output as a clean repository [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:591]
- [x] [Review][Patch] [high] Verify each OCI child manifest config's actual OS and architecture rather than trusting index descriptor labels [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3108]
- [x] [Review][Patch] [high] Resolve the restored consumer assets path from evaluated MSBuild properties instead of hard-coding `obj/project.assets.json` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:3640]
- [x] [Review][Patch] [medium] Discover configured test projects from evaluated test-project semantics rather than a direct case-exact `xunit.v3` reference [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1356]

Applied and verified on 2026-07-19 (chunk 1): applied all 18 review patches (17 high,
1 medium). The complete proposal verification suite passes, including packet Bash parsing,
publication ordering, deterministic Story 1.16 disposition, configured-test discovery contract,
raw-evidence identity and WORM guards, strict A/B/C mutation boundaries, and both platform-smoke
requirements; `git diff --check` also passes. Story 1.20 remains fail-closed because the actual
exact-SHA evidence, release identities, durable approvals, and authorizing A/B/C chain do not yet
exist.

#### 2026-07-17 — Code review chunk 1: proof packet

- [x] [Review][Patch] [high] Retrieve GitHub approval records through the API and require each approving login to match the committed allowlist for its EventStore, release, architecture, or Story 1.16 reviewer role [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1668]
- [x] [Review][Patch] [high] Require the committed critical-evidence manifest to contain exactly the mandatory inventory and reject symlinks or non-basename paths [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1945]
- [x] [Review][Patch] [high] Retrieve and hash the raw evidence bundle, then validate a deterministic gate/log/XML inventory and successful results before A/B/C authorization [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1951]
- [x] [Review][Patch] [high] Parse and revalidate committed AD-11 and source-state evidence against the tested runtime, required versions, replacement authority, clean states, and submodule identities [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1945]
- [x] [Review][Patch] [high] Bind final approvals to the exact evidence-manifest and packet content, require post-gate approval timestamps, and disposition every named matrix limitation [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1668]
- [x] [Review][Patch] [high] Validate exactly one available classification and complete evidence fields under each of the nine named capability sections instead of counting unscoped strings [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2198]
- [x] [Review][Patch] [high] Require every Story 1.20 deferred-work section to carry exactly one explicit allowed closed status instead of checking only for absence of `open-blocking` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2006]
- [x] [Review][Patch] [high] Prevent evidence commit A from weakening the reviewed gate harness or A/B/C verifier by pinning immutable executable-block identities [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1925]
- [x] [Review][Patch] [high] Reconcile and verify the packet's body-level Decision, Owner Review, and Final Decision when commit C authorizes migration [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2249]
- [x] [Review][Patch] [high] Re-query the canonical registry during A/B/C verification and bind the approved repository, immutable digest, child manifests, platform set, and tested-runtime provenance [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2059]
- [x] [Review][Patch] [high] Load source, NuGet, and container consumer pins from a verified authorizing commit C instead of accepting caller-supplied self-consistent identities [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:2339]
- [x] [Review][Patch] [high] Add the configured `samples/Hexalith.EventStore.Sample.Tests` project and compare the mandatory test list with discovered solution test projects [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1215]
- [x] [Review][Patch] [high] Require Story 1.16 follow-up evidence to use a real calendar date and a resolvable durable source tied to the reviewed runtime [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1968]
- [x] [Review][Patch] [medium] Run the lifecycle provenance E2E in supported Debug/project-reference mode rather than Release with source references [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:891]
- [x] [Review][Patch] [medium] Reconcile the packet's stale Story 2.7 `review`/working-tree claims with the canonical committed status and exact-SHA rerun boundary [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:126]

- [x] [Review][Patch] [high] Restore Story 1.16 to fail-closed review state until a named disposition is tied to the committed candidate runtime [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-domain-module-adoption-guardrails-plan.md:9]
- [x] [Review][Patch] [high] Make the AD-11 mutation fixture actually vary repository and installed SDK versions [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:318]
- [x] [Review][Patch] [high] Reject mixed ASP.NET patch bands across every effective 10.x central package pin [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:240]
- [x] [Review][Patch] [high] Compare package output with the literal approved 14-package inventory instead of trusting candidate-owned validators [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1047]
- [x] [Review][Patch] [medium] Generate the NuGet SHA-256 manifest with portable relative package filenames [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1051]
- [x] [Review][Patch] [high] Require the checksum manifest to cover exactly all 14 approved package filenames [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1433]
- [x] [Review][Patch] [high] Restore and rebuild the container project from fresh exact-candidate outputs immediately before publication [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1151]
- [x] [Review][Patch] [high] Recheck source and submodule cleanliness after the publication-capable build [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1163]
- [x] [Review][Patch] [high] Bind provenance to the digest produced by this publication rather than resolving a mutable tag afterward [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1166]
- [x] [Review][Patch] [high] Verify evidence commit A keeps the story and Epic 1 status guards blocked, not only packet front matter [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1318]
- [x] [Review][Patch] [medium] Add a negative A/B fixture where candidate and tested-runtime SHAs differ [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:549]
- [x] [Review][Patch] [medium] Hash consumer-fetched raw manifest bytes and compare them with the approved image digest [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1496]
- [x] [Review][Patch] [medium] Replace the obsolete current-work attribution check with a reproducible historical revision check [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:223]
- [x] [Review][Patch] [high] Persist a hybrid exact-SHA evidence bundle: commit the manifest and critical identity/provenance files under `_bmad-output`, and bind externally retained raw logs by immutable URL and SHA-256 [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:221]
- [x] [Review][Patch] [high] Add an authorizing commit C as B's direct child, with strict path and field whitelists plus executable checks for every evidence pin, durable approval, available parity row, and permitted status transition [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-owner-approved-parity-closure-and-runtime-pin-plan.md:98]
- [x] [Review][Patch] [high] Evaluate effective ASP.NET pins without depending on XML attribute order or line layout [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:245]
- [x] [Review][Patch] [high] Run the source-topology provenance lane in the supported Debug/project-reference mode and retain separate Release/package-mode evidence [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1049]
- [x] [Review][Patch] [high] Capture every evidence artifact promised by the gate table, including build, status, submodule, environment, package-validator, and consumer logs [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1413]
- [x] [Review][Patch] [high] Bind NuGet consumer restore results to the literal approved package IDs and exact approved package bytes [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1662]
- [x] [Review][Patch] [high] Require the container consumer's approved platform file to contain exactly `linux/amd64` and `linux/arm64` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1707]
- [x] [Review][Patch] [high] Require evidence commit A to change the packet and record completed results and durable approval references [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1499]
- [x] [Review][Patch] [medium] Make the cited-path audit cover every repository path category that it claims to verify [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1801]
- [x] [Review][Patch] [high] Revalidate replacement AD-11 authority and environment identity before each major build, package, and publication gate [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:353]
- [x] [Review][Patch] [medium] Recheck ignored inputs after non-publication gates instead of checking only tracked and untracked files [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:513]
- [x] [Review][Patch] [medium] Quarantine or remove a published proof tag when post-publication validation fails [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1300]
- [x] [Review][Patch] [high] Verify container-consumer provenance maps the approved digest to the approved tested runtime SHA [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1709]
- [x] [Review][Patch] [high] Run every configured CI test project in the mandatory closure gate [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1034]
- [x] [Review][Patch] [medium] Reject file-mode changes in pointer-only commit B [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1532]
- [x] [Review][Patch] [high] Reject xUnit evidence runs whose matched tests are all skipped [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:447]
- [x] [Review][Patch] [medium] Synchronize `review_loop_iteration` with the recorded sixth review loop [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:7]
- [x] [Review][Patch] [medium] Update the checked sprint-date contract and verifier to the reconciled 2026-07-17 tracker date [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:55]
- [x] [Review][Patch] [high] Reconcile the mandatory AD-11 ledger assertion with its implementation-complete/evidence-confirmed status and closure evidence [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:200]
- [x] [Review][Patch] [high] Reject duplicate platform manifests instead of accepting a unique-sorted two-platform projection [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1422]
- [x] [Review][Patch] [high] Revalidate publication authority and candidate/source cleanliness at the final action timestamp immediately before `dotnet publish` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1499]
- [x] [Review][Patch] [medium] Scope the publication-order structural verifier to the executable publication block so unreachable duplicate markers cannot satisfy it [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:699]
- [x] [Review][Patch] [high] Commit and validate the final EventStore-owner approval and release-owner disposition records rather than accepting syntactic URL/hash placeholders [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1849]
- [x] [Review][Patch] [high] Validate A's package hash manifest against the literal 14-package release inventory before C may authorize migration [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1856]
- [x] [Review][Patch] [high] Revalidate the committed container provenance's publication-authority, checked-at, and SDK-capture identities during A/B/C verification [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1870]
- [x] [Review][Patch] [high] Require A to record an approved exact-runtime Story 1.16 follow-up disposition before authorizing C can pass [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1738]
- [x] [Review][Patch] [high] Reject A/C while any Story 1.20 deferred-work prerequisite remains `open-blocking` [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1738]
- [x] [Review][Patch] [high] Make C reconcile the Story 1.20 blocker comments and require a non-regressing tracker date instead of changing only status rows [_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md:1962]
- [x] [Review][Patch] [medium] Restore the operational-metadata routing contract removed from the Epic 1 requirements context [_bmad-output/initiative-eventstore/archive-v6/implementation/epic-1-context.md:31]
- [x] [Review][Patch] [medium] Clarify that handler-computed provenance remains `HandlerComputed` while its lifecycle evidence resolves to `Unknown` [_bmad-output/initiative-eventstore/archive-v6/implementation/epic-1-context.md:49]
- [x] [Review][Patch] [medium] Replace the contradictory “Edit freely” generated-context instruction with an explicit planning-source synchronization rule [_bmad-output/initiative-eventstore/archive-v6/implementation/epic-1-context.md:3]
- [x] [Review][Patch] [medium] Expand negative A/B/C histories to cover candidate/runtime mismatch, A runtime drift, semantic B drift, merge/non-direct C, stale approval, open prerequisites, and tracker regression [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md:748]

Applied and verified on 2026-07-17 (chunk 2): applied all 16 review patches and passed the
complete proposal verification suite. The suite now proves final action-time publication
readiness, committed approval records, literal release-package identities, complete container
authority provenance, completed Story 1.16 review, closed Story 1.20 prerequisites, coherent
sprint closure, monotonic tracker chronology, and targeted rejection histories for every guard;
all packet/proposal Bash blocks parse and `git diff --check` passes.

Applied and verified on 2026-07-17: accepted the hybrid evidence-retention and strict
authorizing-commit-C decisions, applied all 16 chunk-1 review patches, and passed the complete
proposal verification suite. The suite includes Bash syntax checks, evaluated-MSBuild AD-11
mutations, skipped-only xUnit rejection, literal configured-suite inventory comparison,
package/container identity fixtures, and positive/negative A/B/C histories; `git diff --check`
also passes.

Applied and verified on 2026-07-16: the complete proposal verification script passes
fail-fast, including every added positive and negative fixture; `git diff --check` also passes.

### 2026-07-16 — Review pass

- intent_gap: 0
- bad_spec: 0
- patch: 17: (high 9, medium 7, low 1)
- defer: 1: (high 1, medium 0, low 0)
- reject: 4: (high 0, medium 2, low 2)
- addressed_findings:
  - `[high]` `[patch]` Preserved the story's fail-closed lifecycle by keeping a `still blocked` packet non-`done` and making the story status consistently `blocked`.
  - `[high]` `[patch]` Replaced prose-only parity commands with literal repository-root commands for every capability lane.
  - `[high]` `[patch]` Added a detached clean-checkout gate that rejects ignored source and configuration inputs.
  - `[high]` `[patch]` Required fresh Release rebuilds so pre-existing assemblies cannot be credited as exact-SHA evidence.
  - `[high]` `[patch]` Added method-list and positive XML-total guards so zero-match xUnit filters cannot pass a gate.
  - `[low]` `[patch]` Added a no-index whitespace check that covers the untracked proof packet.
  - `[medium]` `[patch]` Replaced the vague file-existence assertion with a reproducible all-cited-path check.
  - `[high]` `[patch]` Strengthened release inventory verification from count/uniqueness to the exact 14-package ID set.
  - `[high]` `[patch]` Added exact NuGet and immutable container consumer verification procedures.
  - `[high]` `[patch]` Added clean consumer and EventStore-submodule checks to the gitlink/checkout handoff.
  - `[medium]` `[patch]` Expanded the erasure evidence map through the conditional store and lifecycle admission surfaces.
  - `[medium]` `[patch]` Expanded the batching evidence map through concrete Dapr and in-memory implementations.
  - `[medium]` `[patch]` Expanded lifecycle/provenance evidence through freshness, gateway, controller, cache, generator, and E2E carriers.
  - `[medium]` `[patch]` Expanded delivery-safety evidence through reconciler, retry, outbox, dispatch, and persistence owners.
  - `[medium]` `[patch]` Expanded rebuild evidence through checkpoint, lifecycle, promotion, boundary, cancellation, failure, and resume surfaces.
  - `[medium]` `[patch]` Added the persisted data-protection/key-ring evidence path to cursor compatibility.
  - `[high]` `[patch]` Made the cross-cutting build, test, package, container, compatibility, and owner-disposition gate auditable.

## Auto Run Result

Status: blocked
Blocking condition: prerequisite and owner-approval gate remains unresolved

Summary: Produced and review-hardened a fail-closed parity proof packet. Story 1.19's review
is complete and is no longer a prerequisite blocker. The packet authorizes no consumer
migration because Story 1.16's follow-up review remains undispositioned, the only tested
clean candidate failed the live-sidecar gate, no replacement runtime has passed every gate,
package/container identities are not pinned, and no named EventStore owner has approved the
completed evidence.

Files changed:

- `1-20-owner-approved-parity-closure-and-runtime-pin.md` — recorded the workflow baseline, review triage, follow-up recommendation, and blocked outcome.
- `1-20-owner-approved-parity-closure-proof-packet.md` — added the prerequisite ledger, parity matrix, exact-SHA gate harness, identity pins, consumer guards, verification evidence, and fail-closed decision.
- `sprint-status.yaml` — kept Story 1.20 and Epic 1 in progress while closure remains blocked.
- `deferred-work.md` — recorded the generic dev-auto finalization guard gap exposed by this fail-closed story.

Review findings breakdown: 17 patches applied (high 9, medium 7, low 1); 1 high
pre-existing workflow issue deferred; 4 review findings rejected as non-actionable or
inapplicable to an intentionally blocked packet.

Follow-up review recommendation: `true`; patched counts are high 9, medium 7, low 1.
The weighted medium/low score is `22` (`3 x 7 + 1 x 1`), and high-severity patches also
independently require follow-up review.

Verification performed:

- Exact release manifest inventory: PASS; all and only the 14 approved package IDs are present.
- Cited-path audit: PASS; every extracted repository source, test, evidence, configuration,
  submodule-owned configuration, release-tool, solution, and restore-config path exists.
- xUnit v3 zero/skip probe: PASS; zero-match returned zero with `total="0"`, an all-skipped
  result was rejected, and a positive result plus method listing was accepted.
- Tracked and no-index whitespace checks: PASS; the tracked diff and complete untracked packet are clean.
- Packet structural checks: PASS; all nine closure classifications remain `still blocked`, and migration authorization remains false.
- Exact-SHA production-path gate: FAILED for candidate `85877902...`; the full
  live-sidecar lane and both isolated reproductions retained the lifecycle-cleanup defect.
- Package-build, package-consumer, and container-publication gates: NOT RUN after the
  reproducible live failure; Story 1.19's completed review is no longer the blocker.

Residual risks: Story 1.19's review is complete and is no longer a blocker. Story 1.16's
retained follow-up recommendation still needs explicit reconciliation; the failed candidate
does not supply exact source/package/container identities or complete persisted production
evidence; named owner approval remains absent. No consumer migration is authorized.

### 2026-07-17 current-HEAD reconciliation

- Current clean detached commit `772cdfefa8163704de0f57042af5b0507c1ac771`
  passes the AD-11 executable preflight, the exact former lifecycle failure, its complete
  class, and the 44-test live-sidecar lane. Those two implementation blockers are closed.
- The proof harness incorrectly built the Tenants-dependent E2E in package mode; it now
  selects source mode explicitly for that topology.
- The corrected E2E fails reproducibly with HTTP 404 / `query_projection_missing`. Stale
  base sample registrations (`orders`, `inventory`) do not match the current sample host
  (`counter`, `greeting`), causing the atomic operational-index load to suppress
  `admin:query-types:tenants`.
- Story 2.7 owns only the pre-authorization EventStore registration/harness correction.
  Story 2.12 is the registered backlog owner for later authorized Tenants identity adoption;
  no duplicate Tenants-local story was created.

## Dev Agent Record

### Debug Log

- 2026-07-26: Entered authorizing-C construction over official evidence commit A
  `bf0ce01602b7714078817c5b673278da2ac7da30` and pointer-only commit B
  `e0949996e55d7dfab59e79d780004f66f56edad6`. The exact pre-commit reconstruction caught a
  third fail-closed defect: the AWK sprint transform searched for unindented blocker comments,
  while those comments are nested by two spaces under `development_status`. The transform's
  END guard therefore exits 1 for every possible C. No authorizing C was committed.
- Corrected the verifier to match and preserve the two-space YAML indentation and added
  `PacketAuthorizingSprintTransformMatchesNestedBlockerComments` to bind both sentinel inputs
  and both replacement lines. The prior A/B chain remains non-authorizing history; this
  executable verifier correction must become a new candidate and restart every exact-SHA,
  publication, immutable-evidence, owner-approval, and A/B/C gate.
- 2026-07-26: Entered authorizing-C construction over official evidence commit A
  `7e34153d92b5081bbae65b00370b026b8e2bd540` and pointer-only commit B
  `a1afa56d8af205600d8282a299d94cd163d44d98`. The immutable transform reproduced a second
  fail-closed defect before C was created: `## Final Decision` was the packet's last heading,
  so `skip_final_section` could never clear before the AWK END guard. The exact B-state
  reproduction exits 1 for every possible C.
- Added `PacketAuthorizingFinalDecisionTransformUsesStableTrailingAnchor` first and bound a new
  `## Authorization Record Boundary` after Final Decision. Reset Story 1.16 to its required
  pre-A follow-up state because the published A/B chain remains non-authorizing history; the
  corrected commit must become a new candidate and restart every exact-SHA and owner gate.
- 2026-07-25: Entered Closure Execution Order step 11 at official pointer-only commit B
  `0d492e33104a19d7380e9047085a5b6520546608` over evidence commit A
  `e25eb2d861e63e73fc03a6a647c58666605d7637`. Pre-commit audit proved the immutable C
  reconstruction could never complete: it skipped the B packet's Decision section until
  `### Scoped corrective item`, but evidence commit A had removed that runtime-only heading.
  No authorizing C commit or migration-state edit was attempted.
- Added `PacketAuthorizingDecisionTransformUsesEvidencePacketAnchor` first and confirmed RED
  0/1 against the stale anchor. The packet now resumes at its retained
  `## Prerequisite And Review Ledger` heading; the focused regression passes 1/1, the complete
  packet-integrity class passes 8/8, the complete Contracts assembly passes 763/763, its Release
  build has zero warnings/errors, and all 23 fenced Bash blocks pass `bash -n`.
- Reset Story 1.16's SHA-bound follow-up disposition to its required fail-closed runtime input
  (`followup_review_recommended: true`, no prior candidate disposition suffix). The published
  A/B chain remains immutable audit history but cannot authorize migration; this packet/test
  correction must become a new candidate and restart the exact protocol from zero with fresh
  candidate-bound review, publication authority, evidence, approvals, and A/B/C commits.
- 2026-07-16: Re-read current sprint/story evidence. Story 1.19 is now `done` with an
  approved review disposition; Story 1.16 still retains an undispositioned follow-up flag.
- Selected clean candidate `85877902f8d60a466ab90cd8b68b53838863db1c` and created a
  detached checkout with only the seven root-declared submodules initialized.
- Release solution build passed with 0 warnings/errors. Eighteen unit/focused projects,
  Testing.Integration, AppHost, and Admin UI E2E passed.
- Full live-sidecar validation failed 2/44. The named-dispatch class reproduced 1/6, and
  its normal-delivery method reproduced 1/1, meeting the workflow's three-consecutive-failure
  HALT condition.
- 2026-07-19: Exact PR validation run `29700903245` passed build/package validation and the
  Contracts, Client, Testing, SignalR, and Admin.Abstractions suites, then exposed an intermittent
  `StringWriter` corruption in `ConfigCompletionCommandTests`. Writer injection plus an explicit
  non-parallel `ConsoleTests` boundary made 20 consecutive complete Admin CLI runs pass with the
  same 342/342 count and duration.
- Candidate `15f79b58b106c0bd1903f75d3f60042181be18f2` passed the early exact-SHA gates but
  stopped at the Sample test-project build with 94 Razor/C# diagnostics. The fail-fast harness did
  not reach source-topology, package, container, or external-evidence operations.
- A fresh detached reproduction confirmed that the tracked Razor source, not generated output,
  needed an unambiguous markup transition for Fluent components inside control-flow blocks. The
  corrected Sample UI Release build passed with zero warnings/errors and the complete Sample test
  project passed 117/117.
- Candidate `e4f5ad06a16301237e3cd355f61e7ff2be28aedb` then passed every focused
  capability lane, the source-topology E2E, and the warning-free Release solution build. The
  complete cross-cutting inventory stopped at Admin MCP with 320 passed, eight skipped, zero
  failed of 328. All eight are the frozen DW2 red-phase scaffolds that this story is forbidden to
  enable before their later live transcript exists.
- Initially reconciled the two contracts with a committed, exact eight-test skip allowlist. That
  first repair checked fully qualified names, reasons, assembly, evidence name, aggregate counters, and every
  child result in the initial run, raw bundle, and A/B/C revalidation paths; all other skips still
  fail closed.
- Candidate `689f71bf696246ab271956a3a1c218d6e51386fb` proved that first repair was too
  narrow: it passed every focused lane, the clean Release solution build, and the Admin MCP
  inventory, then failed closed at Admin Server with 717 passed, 18 frozen DW2 scaffolds skipped,
  and zero failed of 735. No publication occurred.
- Audited the remaining configured assemblies and replaced the single-lane exception with six
  exact name/reason inventories: Admin MCP 8, Admin Server 18, Admin UI E2E 2, deferred-work
  governance 19, operational evidence 54, and Server 25. The 126-case manifest binds each lane,
  assembly, count, deferred-work scope, and canonical SHA-256; every other skip still fails closed.
- The separately scoped prerequisite corrective-work stream, owned by `jpiquot` and executed on
  the candidate-correction branch, is not Story 1.20 implementation or owner-approval evidence.
  Its scope is limited to defects that prevent the exact-SHA gates from executing faithfully;
  final named approval remains outstanding and is not inferred from this corrective work.
- Candidate base `095b85b4fb4bacae3bd16450dbda4044c53079ad` exposed four independent
  cross-cutting gate defects after the original 75-failure run was reduced: test command routing
  retained the mandatory DAPR projection-activation outbox, the writer-protocol health check was
  not removed by no-sidecar test overrides, six Aspire collections shared app IDs/state while
  running concurrently, and the disposable security topology never performed the explicit v2
  writer cutover required by its fail-closed health contract.
- Replaced the mandatory outbox with an in-memory no-op at the same test boundary as the fake
  command router, removed the writer-protocol health check only in the explicit no-DAPR helper,
  serialized all shared Aspire topologies, and made the security fixture obtain an admin token and
  record a disposable writer-protocol cutover before requiring `/health` to be ready.
- The reduced full run then exposed two pre-existing contract defects: the documented
  `InvocationTimeoutSeconds` value was never applied to domain-service HTTP calls, and the Aspire
  contract client retried unsafe command POSTs. The invoker now enforces linked cancellation with
  startup validation, while the fixture disables retry for unsafe HTTP methods. The conflict
  simulator also propagates the production `messageId` needed for rejected-status persistence.
- Initialized only the root-declared `references/Hexalith.Tenants` dependency and rebuilt with
  `UseHexalithProjectReferences=true`; no nested submodule was initialized. The diagnostic
  source-topology assembly passed 235 and skipped one bootstrap log-buffer observation in
  1,534.222 seconds, so the zero-unexpected-skip contract rejected it as non-authorizing. The
  complete Server suite passed 2,756 with the exact 25 frozen ATDD skips of 2,781, and Testing
  passed 152 of 152. The bootstrap proof must be corrected and the full source-topology gate rerun.

#### 2026-07-20 — Adversarial review of candidate gate corrections

- [x] [Review][Patch] Retry disposable writer-protocol activation within the bounded topology startup budget [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:240]
- [x] [Review][Patch] Activate only when the detailed health report identifies the writer-protocol marker as the blocking check [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:243]
- [x] [Review][Patch] Translate every non-caller HTTP cancellation into the domain-service failure contract [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:75]
- [x] [Review][Patch] Reject invocation timeout values outside the supported bounded range during startup validation [src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:85]
- [x] [Review][Patch] Preserve structured tenant/domain context on domain-service timeout failures [src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs:87]
- [x] [Review][Patch] Make no-sidecar health-check removal independent of service-registration order [src/Hexalith.EventStore.Testing/Fakes/TestServiceOverrides.cs:37]
- [x] [Review][Patch] Preserve cancellation semantics in the no-op projection activation outbox [src/Hexalith.EventStore.Testing/Fakes/TestServiceOverrides.cs:53]
- [x] [Review][Patch] Verify caller cancellation remains unwrapped [tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprDomainServiceInvokerTests.cs:117]
- [x] [Review][Patch] Verify fail-fast validation for zero, negative, and excessive invocation timeouts [tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs:18]
- [x] [Review][Patch] Cover the no-op outbox completion and deferral operations [tests/Hexalith.EventStore.Testing.Tests/Fakes/TestServiceOverridesTests.cs:18]
- [x] [Review][Patch] Pin the configured invocation timeout duration in the regression test [tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprDomainServiceInvokerTests.cs:117]
- [x] [Review][Patch] Assert conflict-status persistence under the submitted message identity [tests/Hexalith.EventStore.IntegrationTests/EventStore/ConcurrencyConflictIntegrationTests.cs:104]
- [x] [Review][Patch] Separate prerequisite corrective-work attribution from this evidence-only story [1-20-owner-approved-parity-closure-and-runtime-pin.md:489]
- [x] [Review][Patch] Derive the disposable cutover marker from the exact runtime source commit and verify persisted read-back [tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs:22]
- [x] [Review][Patch] Replace the unexpected Tenant bootstrap skip with deterministic persisted-event verification [tests/Hexalith.EventStore.IntegrationTests/ContractTests/TenantBootstrapHealthTests.cs:57]

Applied and verified on 2026-07-20: all 15 candidate-gate review patches are resolved. The
complete Server assembly passed 2,762 with the exact 25 frozen ATDD skips of 2,787; Testing
passed 152 of 152; the corrected Tenant bootstrap and conflict persistence proofs each passed
without skips; and the disposable security topology activated and read back its schema-1,
writer-protocol-v2 marker for exact source commit `97665d4606725478f60f55cfc285dbdb3913fa0f`.
This review closure validates only the separately scoped prerequisite corrections and does not
override Story 1.20's external evidence and named-approval gates.

#### 2026-07-21 — Docker/Dapr exact-gate unblock

- Confirmed Docker 29.6.1, Dapr CLI 1.18.0/runtime 1.18.1, the four self-hosted Dapr
  infrastructure containers, and the complete source Aspire topology were healthy before the
  detached gate attempt. The Aspire application topology was then stopped cleanly so no reserved
  app ID could contaminate the proof.
- Clean official-main candidate `4cb7738d6cfad8a9a99638644ac5de77f902245e` passed AD-11,
  all Story 1.11-1.19 capability lanes, the warning-free Release solution build, broad project
  suites, and the browser E2E lane. Its 258-test Debug/source integration assembly failed only
  `TenantBootstrapHealthTests` after the Redis chaos collection: 257 passed, one failed, zero
  skipped. The same bootstrap test passed 1/1 in isolation.
- A deterministic same-fixture sequence reproduced the failure at 3/4 passed. Redis container
  logs established that the default Docker stop deadline killed Redis while it was saving the
  final snapshot for a roughly 2 GB, 1,017,331-key data set. Restart then loaded an older RDB and
  lost the just-persisted bootstrap event.
- Corrected the chaos harness to allow a 90-second graceful Redis stop and to wait for
  `redis-cli PING`/`PONG`, not merely an open TCP port. The deterministic sequence then passed
  4/4 in 97.347 seconds.
- Added an optional `R10A2_EVIDENCE_DIRECTORY` boundary to the SignalR runtime proof and set it
  to the detached evidence root in the mandatory harness. The proof passed 1/1 in 187.403 seconds
  and left no generated file in the candidate checkout.
- The complete patched Debug/source integration assembly passed 258/258 with zero skips in
  1,450.691 seconds. The proof-packet integrity suite passed 3/3, and every fenced Bash block
  passed `bash -n`. This is corrective working-tree evidence, not an exact committed runtime
  authorization: a fresh committed candidate must rerun the protocol from zero.

#### 2026-07-22 — Exact-gate hot-reload readiness correction

- Clean official-main candidate `c6b72caa4ed90ea55a29644f0e40a0e5c44cf791` passed AD-11,
  every focused capability lane, the warning-free Release solution build, and the configured
  cross-cutting project suites through the Debug/source integration assembly.
- The complete 258-test integration assembly stopped the fail-fast run at 257 passed, one failed,
  zero skipped. `HotReloadTests.ProcessCommand_AfterDomainServiceRestart_CompletesSuccessfully`
  received HTTP 500 instead of 202 on the first command submitted after the sample restart; no
  package, container, external-evidence, approval, or publication operation followed.
- An isolated clean-candidate rerun passed, confirming an intermittent readiness race. The
  passing trace showed the start command completing at `23:06:45.435`, the command POST beginning
  at `23:06:45.440`, and the replacement sample not listening until `23:06:46.375`.
- A direct sample `/health` probe was insufficient: a repeated run returned 200 while the sample
  Dapr sidecar simultaneously classified its app channel unhealthy, and the following command
  still failed 500. Dapr's own `/v1.0/healthz` also remained 204 across the stopped-app window.
- The corrected restart helper now observes a side-effect-free
  `POST /admin/operational-index-metadata` through EventStore's Dapr sidecar. It requires the
  invocation to become unavailable after stop and successful after start before issuing any
  non-idempotent command; command POSTs are never retried by the correction.
- The integration project source-mode Debug build passed with zero warnings/errors. The formerly
  failing method passed three consecutive review-patched fresh-topology runs (40.554, 45.506, and
  55.702 seconds), and the complete `HotReloadTests` class passed 3/3 in 117.017 seconds. The pure
  readiness parser/polling suite also passed 11/11. Exact commands, timestamps, result/log paths,
  input hashes, and artifact SHA-256 values are recorded in the proof packet's
  `2026-07-22 review-patched corrective verification` section. These are corrective working-tree
  results; a new committed candidate must restart the exact protocol from zero.

#### 2026-07-22 — Exact-SHA closure gate run against committed candidate `440ff4cb`

- The committed hot-reload readiness correction landed clean on official main as
  `440ff4cb36a9ea1446024f3906c132b0398e881f`, so the closure protocol was restarted from zero
  against it (Closure Execution Order steps 3-6) from a fresh detached checkout with only the seven
  root-declared submodules initialized non-recursively. `git rev-parse HEAD` equalled the candidate
  before and after every gate; no nested submodule was initialized. AD-11 verified exact: SDK
  `10.0.302`, effective ASP.NET `10.0.10`, installed `Microsoft.NETCore.App` /
  `Microsoft.AspNetCore.App` `10.0.10`; no replacement-authority record was required.
- Story 1.16 follow-up review re-verified technically at this SHA: both the lifecycle fix
  (`7b73a2f5...`) and Story 2.7's source-topology correction (`fd8ab24d...`) are ancestors of the
  candidate; `NamedProjectionDispatchLiveSidecarTests` 6/6 (including the formerly-failing
  `NormalDelivery_...` method), full `Server.LiveSidecar.Tests` 49/49, `Server.Tests`
  2874 total / 2849 passed / 25 DW1 skips / 0 failed, `Contracts.Tests` 756/756. No regression. The
  named `story_1_16_reviewer` durable GitHub-sourced disposition remains an unresolved
  human-authority gate; it is not inferred from this technical re-verification.
- Release solution build passed 0 warnings / 0 errors. Twenty-two of the twenty-three mandatory
  test lanes passed with zero failures and exactly the 126-case allowlisted skips (DW1 25, DW2
  8+18, DW4/DW9 54, DW5 2, DW6 19) and zero unexpected skips anywhere; the known `Server.Tests`
  CA2007 build failure did not reproduce at this candidate.
- The 14-package release inventory built exactly (no extra, none missing), passed the package and
  consumer-restore validators, and was SHA-256 hashed (recorded under the scratchpad proof
  evidence root).
- The one lane that did not return a clean, trustworthy result was the full Debug/source
  `Hexalith.EventStore.IntegrationTests` assembly: 269 total / 241 passed / 28 failed / 0 skipped in
  3031.9s (~2x the historical baseline). Every one of the 28 failures is a timeout/cancellation
  signature (`TaskCanceledException` / Polly `TimeoutRejectedException` on the 60s `HttpClient`),
  spread uniformly across unrelated feature areas, plus one `address already in use` port collision.
  A concurrent, unrelated `Hexalith.Works` Aspire session
  (`/home/administrator/projects/hexalith/works`, running its own Story 4.7 integration lane) was
  observed registering the same reserved `eventstore` / `eventstore-admin` Dapr app-ids against the
  shared placement/scheduler/Redis for the entire run window, and was still cycling those app-ids
  when this gate concluded. Verdict: environmental interference, not a candidate regression and not a
  verified pass. This lane must be re-run in an isolated environment before the detached exact-SHA
  production-path gate can be treated as satisfied.
- Container build/publication (Closure Execution Order step 7) was not entered. No git commit, no
  registry interaction, no GitHub approval-API call, and no external/WORM upload occurred; this run
  produced no owner approval or authorization evidence, and no repository file was modified (the run
  was a read-only verification against the committed HEAD).
- Isolated re-run of the integration lane was then attempted after the interfering session was
  reported finished (`dapr list` empty at launch, 13:58). It ran clean for ~9 minutes, but the
  concurrent `Hexalith.Works` Aspire AppHost auto-restarted at ~14:07 and re-registered the reserved
  `eventstore` app-id against the shared placement (two `eventstore` app-ids captured simultaneously
  at 14:11:53). The run was aborted at ~14:12 on detected contention rather than crediting a second
  polluted result. Because that auto-dev session (a concurrent `bmad-loop`/Works loop) auto-cycles
  its Aspire topology every few minutes on the shared `dapr_placement`/`dapr_scheduler`/`dapr_redis`,
  a reliable ~50-minute quiescent window is not available while it runs. The integration lane
  therefore remains environmentally blocked — not a `440ff4cb` defect — and must be re-run either
  with that loop genuinely paused for the full duration or against isolated Dapr infrastructure
  (dedicated placement/scheduler/Redis on distinct ports). This aligns with the existing closure
  requirement to pause the concurrent auto-dev loop before the A/B/C authorization chain.
- After the concurrent loop was stopped, the shared Dapr state was cleaned (owner-approved): the
  bloated shared Redis (1,023,104 keys / 1.94 GB accumulated across runs) was `FLUSHALL`-ed and
  `dapr_placement` / `dapr_scheduler` restarted. A pristine-environment full-assembly re-run reduced
  the failure set from 28 to a single-rooted cascade and identified the true root cause:
  `QueryResponseProvenanceE2ETests.LiveHandlerRoute_WithCurrentProjectionValidator_NeutralizesProjectionEvidence`
  fails at `AspireContractTestFixture.RestartEventStoreWithClearedHandlerQueryTypesStateAsync`
  (`AspireContractTestFixture.cs:137`) with `Failed to stop resource 'eventstore-<suffix>'`. daprd
  starts each EventStore sidecar with an infinite actor graceful-shutdown timeout; under
  full-assembly load the fixed-name actors on the shared placement/scheduler do not drain promptly,
  so daprd waits indefinitely, the app never terminates, Aspire DCP's `StopCommand` returns
  `Success=false`, and the half-stopped resource wedges the entire `AspireContractTestFixture`
  collection — every subsequent test then fails with a pure 60s `HttpClient` / Polly timeout. The
  ~27 downstream failures are all cascade from that one wedge.
- Root-cause classification: an Aspire-DCP / daprd resource-stop flake under full-assembly
  conditions on shared Tier-3 infrastructure — NOT a `440ff4cb` defect. Evidence: the root test and
  its cascaded neighbours pass 5/5 (method ×3, full class ×2) and 1/1 in isolation from the clean
  worktree; `git show 440ff4cb` changes only `HotReloadTests.cs`, the new
  `DaprInvocationReadinessProbe(.Tests).cs`, four `_bmad-output/` docs, and the Tenants submodule
  pointer — it does not touch `AspireContractTestFixture.cs` (unchanged since `f6db558c`) or
  `QueryResponseProvenanceE2ETests.cs` (unchanged since `15f79b58`); the clean 258/258 baseline
  `4cb7738d` (2026-07-21) is an ancestor and the +11 tests are exactly the added hot-reload readiness
  tests. The identical "Failed to stop resource" was also run-1's odd-one-out failure, before any
  placement/scheduler restart, and it reproduces at both pristine (384-key) and bloated (1.94 GB)
  Redis — ruling out the restart, Redis bloat, and foreign contention as the trigger. This is the
  documented Tier-3 constraint (shared Dapr placement + fixed-name actors → hangs; DCP-stop
  cascades; suite not gated in CI). The full 269-test integration assembly therefore cannot be shown
  green as a single run in this shared environment, but the failure is not attributable to the
  candidate. A durable fix is test-infrastructure work outside this evidence-only story (a finite
  daprd graceful-shutdown timeout for the test topology, or per-collection unique app-ids as the
  live-sidecar lane already uses).

#### 2026-07-23 — Clean-store cutover and full-assembly restart unblock

- A fresh detached attempt at clean candidate
  `8fe161c08649a8cee850306c21801fa380e8e571` passed the source-mode Debug build with zero
  warnings/errors, then could not produce an integration result because every Aspire fixture
  waited for EventStore health while clean Redis correctly lacked the global writer-protocol
  marker. The attempt also caught the packet's Dapr conflict monitor reporting a gate-owned
  `sample` process during teardown.
- Added one shared disposable-topology lease that acquires an atomic Redis lock, snapshots and
  removes the marker, invokes the production administrator cutover endpoint, verifies schema 1 /
  protocol 2 / commit identity, and restores the exact prior dump and TTL before releasing the
  lock. All five shared Aspire fixture families now cut over before their first EventStore-health
  wait and clean up marker/environment state after partial initialization as well as normal exit.
- Corrected health parsing to allow healthy or degraded sibling checks only when the exact
  writer-protocol check is the sole unhealthy dependency. Malformed JSON, case drift, and any
  additional unhealthy check still fail closed.
- Live process inspection showed Aspire DCP stopping/reparenting its monitor while the EventStore
  child remained alive. Added a Development-only shutdown endpoint that is mapped only with an
  explicit 32-character-or-longer token, conceals wrong tokens with 404, and requests application
  shutdown only after the accepted response completes. The restart fixture now waits for the
  authoritative terminal state before deleting Redis state and restarting; DCP stop remains a
  bounded diagnostic fallback.
- Focused endpoint/lease/cutover tests passed 19/19. The formerly failing restart-based query
  provenance method passed 1/1. The complete corrected Debug/source integration assembly then
  passed 278/278 with zero failed, errors, skips, or not-run cases in 1,613.834 seconds; its build
  had zero warnings/errors. Post-run checks found no Dapr/DCP/daprd/EventStore residue and neither
  the writer marker nor isolation lock in Redis.
- Hardened the exact-gate Dapr monitor with an inherited per-run ownership token plus live/zombie
  checks, eliminating the teardown ancestry race without accepting a live external reserved app.
  Its extracted behavioral contract and the three existing packet-integrity tests pass 4/4.
  All evidence in this entry is local corrective working-tree evidence on base `999b36ca...`, not
  a selected exact runtime, immutable upload, owner approval, or migration authorization.

#### 2026-07-23 — Exact-SHA pre-publication pass and container-command correction

- Clean official-main candidate `0b12950f12e9365fd48e3fe085ab626f9d09dfc5` passed the
  complete detached pre-publication protocol: warning-free Release solution build, all focused
  capability lanes, 77 identity-bound xUnit results with 9,071 passed and exactly 126 allowlisted
  deferred skips, the complete Debug/source integration assembly at 278/278, the complete
  live-sidecar assembly at 49/49, and the exact 14-package build/hash/consumer/tool-install gate.
  The conflict monitor recorded zero external Dapr app-ID conflicts, and both the candidate and
  source worktrees remained clean.
- The named Story 1.16 follow-up record and a distinct, scoped release-owner publication record
  were validated from issue 324. Immediately before the first publication-capable command, the
  authority bytes and action timestamp were frozen and revalidated against the exact candidate,
  registry repository, and quarantine tag.
- Publication stopped before build or registry write because the packet passed
  `ContainerRuntimeIdentifiers=linux-x64;linux-arm64` without preserving quotes inside the
  MSBuild argument. MSBuild treated `linux-arm64` as a second property switch and returned
  `MSB1006`. Read-only registry inspection confirmed that the quarantine tag does not exist.
- Reconciled the executable packet with the landed Story 3.12 container contract: both
  `RuntimeIdentifiers` and `ContainerRuntimeIdentifiers` now receive the Alpine-compatible
  `linux-musl-x64;linux-musl-arm64` set as one argument, OCI format is explicit, provenance binds
  both properties and the image format, and the Production smoke receives the fixed non-secret
  JWT override with the shared 180-second startup budget. Added a packet-integrity regression
  test for those exact invariants. This correction requires a new committed candidate, a full
  exact-SHA rerun, and replacement human records bound to the new SHA and quarantine tag.

#### 2026-07-24 — Exact-SHA gate pass and restore-graph correction

- Clean official-main candidate `9cbefb310d2d2676654f3d8edadd770c84f47a11` passed the
  complete detached pre-publication protocol from a fresh checkout: warning-free Release solution
  build; 77 identity-bound xUnit results with 9,072 passed, exactly 126 allowlisted deferred skips,
  and zero failed/errors/not-run; complete Debug/source integration assembly 278/278 with zero
  skips in 1,595.887 seconds; exact 14-package inventory and consumer/tool-install gates; and zero
  external Dapr registration conflicts. Both candidate worktrees remained clean.
- The owner corrected the Story 1.16 durable review record, and the packet validated it and the
  separate release-owner publication authority directly from issue 324 against the exact candidate
  SHA, repository, and quarantine tag. The action-time authority bytes and check timestamp were
  frozen before the publication-capable command.
- Publication again stopped before registry write. Restore created only the portable `net10.0`
  assets graph, while the subsequent `--no-restore` multi-architecture publish required
  `net10.0/linux-musl-x64` and `net10.0/linux-musl-arm64`; the SDK returned `NETSDK1047` for both
  missing targets. Read-only registry inspection confirmed the exact quarantine tag is absent.
- The frozen restore command now receives the same single-argument Alpine multi-RID set as publish,
  and the existing packet-integrity test requires exactly those two occurrences. A direct restore
  with the frozen arguments produced both `net10.0/linux-musl-x64` and
  `net10.0/linux-musl-arm64` targets; the Release solution build passed with zero warnings/errors,
  the focused regression passed 1/1, the integrity class passed 4/4, and every packet Bash block
  passed `bash -n`. This is another packet-only corrective change: a newly committed SHA must
  restart the entire exact protocol and obtain replacement SHA-bound Story 1.16 review and
  publication-authority records.

#### 2026-07-24 — First successful container publish; BOM digest-capture correction

- Clean official-main candidate `f0a72928...` passed the complete detached Phase-1 exact-SHA gate
  from a fresh checkout: AD-11 exact-baseline (SDK 10.0.302 / ASP.NET+runtime 10.0.10), all eight
  capability lanes, warning-free Release solution build, 77 identity-bound xUnit results with exactly
  126 allowlisted deferred skips and zero failed/errors/not-run, the complete Debug/source
  integration assembly 278/278 (after one re-run: three `CommandLifecycleTests` failed transiently on
  a fast `DaprApiException` under full-assembly Tier-3 load and passed 6/6 in isolation with the Dapr
  conflict monitor empty), live-sidecar 49/49, and the exact 14-package build/validate/SHA-256 gate.
- The container publication then SUCCEEDED for the first time in this story's lineage: the multi-arch
  OCI index `sha256:fbb5664f1b0e9c95b508244b69b7ef4c3ccecd0cd7ecaf3020d9c4cf4269bbae` (exactly
  `linux/amd64` + `linux/arm64`) was pushed to
  `registry.hexalith.com/eventstore:quarantine-proof-f0a72928...`.
- The gate then failed AFTER the push at the digest-identity check: the capture target's
  `WriteLinesToFile Encoding="UTF-8"` emits a UTF-8 BOM on SDK 10.0.302, so the captured digest read
  as `<BOM>sha256:...` and failed `^sha256:[0-9a-f]{64}$`; no manifest/child/smoke/provenance
  evidence followed. This is a latent packet harness defect exposed only now that a publish first
  completed; the published artifact itself is correct.
- Corrected the capture target to write the digest as `ASCII` (BOM-free) and made the read strip any
  BOM defensively, with a `ProofPacketValidatorIntegrityTests` regression assertion (class 4/4). This
  is a packet-only correction: a new committed SHA must restart the entire exact protocol from zero,
  and the orphaned `quarantine-proof-f0a72928...` tag is superseded.

#### 2026-07-24 — Multi-arch publish method + package-log corrections (validated on a working image)

- With the BOM fix on candidate `bcab5253`, the container publish reached post-push validation for
  the first time and exposed two further latent defects, both fixed and regression-tested against a
  working published image rather than one restart per bug.
- The `-p:PublishProfile=DefaultContainer` form pushed both architectures to the single
  `quarantine-proof-<sha>` tag, leaving the platform manifests untagged; this registry's GC removed
  them, so the published index referenced 404 child manifests and `docker pull --platform` failed.
  Switching to the Builds-proven `/t:PublishContainer` target (with an inline RID restore) emits
  persistent per-platform tags (`<tag>-linux-musl-x64` / `-arm64`); the republished `bcab5253` index
  (`sha256:b83dd2ce...`) then passed child-config validation, both platform smokes, and
  `docker pull --platform` for `linux/amd64` and `linux/arm64`.
- `validate_literal_package_inventory` printed nothing on success, so its tee'd
  `literal-package-inventory.log` was empty and the raw-evidence bundle's required-log `test -s`
  check failed; it now prints a success line, and the raw-evidence bundle (block 14) built cleanly.
- Both corrections carry `ProofPacketValidatorIntegrityTests` regression assertions (class 4/4).
  Packet-only changes: a new committed SHA must restart the full protocol from zero.

#### 2026-07-21 — User-approved direct closure of the ten new review findings

- Checked the EventStore plan before editing. Stories 2.7 and 3.12 already own the older routing,
  harness, and publication prerequisites, but no separate planned story owns the ten findings
  added at `014bd00a9ef6d3eac2e4900feedbedc093fab188`; the user therefore approved direct correction
  under Story 1.20. No Story 28.1 or consumer migration was created or authorized.
- Removed the global standard-resilience handlers only from the named domain-service invocation
  client, retained DAPR as the resiliency owner, and made the configured timeout deterministic
  through `TimeProvider`. Cancellation/failure telemetry now uses source-generated logger methods.
- Isolated the security fixture from the store-global writer-protocol marker by snapshotting and
  deleting prior state before activation, refusing to overwrite a marker subsequently owned by a
  different source commit, and restoring the prior state on every shutdown path. Remediation
  checklist category 3 applies; the ownership/refusal path and transient retry classifications are
  explicit, while unrelated remediation categories are not applicable to this delta.
- Replaced the conflict claim with a live DAPR state-store proof, and strengthened the tenant
  bootstrap proof to follow the persisted event correlation through the production DAPR command
  index to its message-primary terminal `Completed` status.
- Added host-start validation for the accepted one-second boundary and invalid zero value,
  deterministic unsafe-POST attempt counts, deterministic 408/429/5xx activation decisions, and
  explicit `ConfigureAwait(true)` in xUnit methods as required by the active analyzer.
- Validation: Server and both source/package Integration Release builds completed with zero
  warnings/errors; runner discovery moved from Server `2560` to `2563` methods and Integration
  `234` to `237`; focused Server passed 15/15, package-mode Integration passed 11/11, live DAPR
  conflict persistence passed 1/1, and source-topology tenant bootstrap passed 1/1 without skips.
- The complete Server assembly remains non-authorizing: 2,836 passed, 25 frozen ATDD cases
  skipped, and 11 existing logging assertions failed of 2,872. All 11 expect `Log<object>` while
  the runtime emits source-generated `Log<LoggerMessageState>`; the failures reproduce in
  isolation and do not include a changed Story 1.20 test. The exact-SHA closure, immutable
  evidence, package/container identities, named approvals, and A/B/C chain remain outstanding.
- While validation was running, an external process authored and pushed the 14-path corrective
  delta as `e7629a51f241442259dda98555db026f34bfdc31` (`fix: 1.20 blocked`). This agent did not stage,
  commit, or push that change and preserved the externally advanced `main`/`origin/main` state.

#### 2026-07-25 — Exact-SHA gate, first WORM lock, and two never-run block defects (candidate `f692f903`)

- Candidate `f692f903d31bf818a71e045747ef89601c8483cb` (PR #329, the Tier-3 Aspire fixture
  Dapr-invocation-readiness gate) superseded `ba0418e9`, so the protocol restarted from zero with
  fresh SHA-bound human records: Story 1.16 follow-up disposition (issue 324 comment `5078584209`)
  and pre-publication container authority (comment `5078585228`, expiring 2026-08-24).
- Phase-1 needed three runs. Run 1 failed the full source-topology assembly 277/279 when the
  `tenants` resource died on an ephemeral-port collision (`Failed to bind to address
  https://127.0.0.1:46283: address already in use`); its two tests passed 2/2 in 45.211s in
  isolation. Run 2 failed 278/279 on
  `HttpStaleETagProofE2ETests.IncrementCounter_CurrentETagReturns304_StaleETagRequeriesAfterProjectionChange`
  with an immediate `500 actor-exception`; it passed 1/1 in 32.612s in isolation. The Dapr conflict
  monitor was empty in both runs, so neither was foreign contention. Run 3 was clean: 77
  identity-bound results, 9,200 cases, 9,074 passed, 0 failed/errors/not-run, exactly the 126
  allowlisted deferred skips, complete Debug/source integration 279/279 in 1,584.878 seconds,
  live-sidecar 49/49, and the exact 14-package build/validate/SHA-256 gate.
- The first container publication pushed OCI index
  `sha256:f74a4ee89a9b5c839214858f64f3c0352bab1d4c9825a26cea1f29b19b7c42ff` but failed its
  post-push `linux/arm64` smoke: this host had rebooted, so no `qemu-aarch64` `binfmt_misc` handler
  was registered and the digest-pinned arm64 container died with `exec /usr/bin/dotnet: exec format
  error`. After registering emulation the re-published index
  `sha256:bad8c4fae6edaf1a9c0fbc3cec4d5b936480d671dde8ce4eed8c758f96105755` passed manifest,
  child-config, and both platform smokes for exactly `linux/amd64` and `linux/arm64`.
- The raw-evidence bundle (`sha256:e0cbfb2cea0f0c7a0bac50f8fd7534443e0f77cf07c1e768ff7962a0de9ede30`)
  was uploaded to `hexalithevidence/story-1-20`, byte-verified against the local bundle through the
  adapter before locking, and then given an irreversible version-level WORM policy: object version
  `2026-07-25T15:25:17.4330510Z`, mode `locked`, retention `2033-07-26T00:00:00Z`.
- Block 15 then failed closed on its first-ever execution: it assigns the provider adapter's
  `--output` paths from bare `mktemp`, which creates the file, while the adapter asserts
  `test ! -e "$OUTPUT"` so a partial or stale artefact can never be credited. Three invocations were
  affected (block 15 download, block 16 describe and download) and a fourth describe target carried
  no absence guard at all. The never-executed approval and A/B/C blocks were therefore unreachable.
- Owner review of the same never-run region found a second defect: the A/B/C verifier's container
  smoke started the image with `ASPNETCORE_URLS` only, omitting the four
  `Authentication__JwtBearer__*` settings the publication smoke injects — the exact cause of the
  v3.77.1 amd64 failure — and bounded readiness at 90 seconds against publication's 180, which is
  fragile for emulated `linux/arm64` (75 polls observed). Both defects would have failed the
  protocol after the irreversible WORM upload and both owner approvals.
- Corrected both: adapter outputs are now directory-scoped, non-existent paths with explicit
  absence guards, and the verifier smoke matches the publication smoke's startup environment and
  readiness budget. Added two `ProofPacketValidatorIntegrityTests` regressions binding the adapter
  non-overwrite contract and the two smokes' shared startup contract; the class passes 6/6, all 23
  packet Bash blocks pass `bash -n`, and `git diff --check` is clean. This is a packet-only
  correction: a new committed SHA must restart the entire protocol from zero with replacement
  SHA-bound human records, and the `f692f903` quarantine tag, WORM object, and records are
  superseded.

#### 2026-07-25 — Pre-gate paired-contract audit and first single-run Phase-1 pass (candidate `eb59649b`)

- Applied the standing lesson from the previous cycle before running anything: statically diff every
  paired contract in the never-executed blocks 15/16 against its block-13/14 twin *before* any WORM
  upload. Both PR #330 corrections verified present — all four provider-adapter `--output` paths are
  directory-scoped and preceded by explicit `test ! -e` absence guards, and the A/B/C verifier smoke
  now matches the publication smoke exactly (same four `Authentication__JwtBearer__*` settings, same
  180-poll readiness budget).
- Audited six further twins that PR #330 did not touch, all consistent: the seven-year retention
  helpers are logically identical; both WORM validators require
  `hexalith.eventstore.provider-worm-object-proof/v2` with `locked == true`; block 16's archive check
  is stricter than block 15's but compatible with block 14's flat regular-file bundle; the container
  manifest/child-config/platform contracts agree on exactly `linux/amd64` + `linux/arm64`; and the
  GitHub record round-trip agrees on `jq -j` (no-trailing-newline) bytes for both the stored record
  and `body_sha256`. The capability/limitation contract was verified by extraction rather than
  inspection: block 15 derives the expected IDs from the approval subject while block 16 compares a
  hard-coded literal, and the two sets match exactly at 9 capabilities / 32 limitations with no
  duplicates.
- Recorded one latent, non-blocking asymmetry for a future packet pass: block 15 dedupes limitation
  IDs with `sort -u` while block 16 uses plain `sort` plus a jq uniqueness assertion, so a record
  carrying duplicate IDs would pass approval and only fail after the irreversible WORM lock. It
  cannot fire today because the approval subject is a packet literal with no duplicates.
- Confirmed Phase-1 requires no human authority record: the Story 1.16 follow-up disposition and the
  container publication authority are consumed only in blocks 13/15, so the read-only gate is
  unattended-runnable. Environment verified first — `qemu-aarch64` `binfmt_misc` still registered (no
  reboot since the last cycle), Dapr infrastructure containers up with no registered apps, no
  competing Aspire AppHost, 758 GB free.
- Regenerated the driver from the packet for this cycle rather than reusing a banked copy
  (1,372 lines, `sha256:9d1bf5fb8c204d5eab51cf3573b352fb3d282d732be6e03e899cd9b28645ad52`), blocks
  `[1, 3-10, 11, 12, 2]` concatenated into one shell under
  `TMPDIR=/home/administrator/tmp-story-1-20`.
- Phase-1 passed **clean on the first run** — the first candidate in this lineage to do so
  (`bae137d9` and `f692f903` each needed three). AD-11 verified exact at the candidate: SDK
  `10.0.302`, effective and installed ASP.NET `10.0.10`, installed runtime `10.0.10`, no
  replacement-authority record required. 77 identity-bound xUnit results, 9,202 cases, 9,076 passed,
  **0 failed / 0 errors / 0 not-run**, and exactly the 126 allowlisted deferred skips in their exact
  frozen distribution (Server 25 DW1, Admin MCP 8 + Admin Server 18 DW2, operational evidence 54
  DW4/DW9, Admin UI E2E 2 DW5, deferred-work governance 19 DW6).
- The historically flaky lanes were green on the first attempt: the complete Debug/source
  `Hexalith.EventStore.IntegrationTests` assembly passed 279/279 with zero skips in 1,573.534 seconds,
  and the complete live-sidecar assembly passed 49/49. The Dapr conflict monitor recorded zero
  external app-ID registrations (`conflicting-dapr-apps.jsonl` empty), so no foreign contention was
  masked. The Release solution build completed with zero warnings and zero errors.
- The exact 14-package inventory built with no extra and none missing at version
  `999.1.20-proof.eb59649b29a0`, passed the literal-inventory, package-consumer restore, and
  tool-install validators, and was SHA-256 hashed. `git rev-parse HEAD` equalled the candidate before
  and after every gate; the only source-state delta across the run is generated `bin`/`obj` ignored
  input, which the acceptance boundary explicitly permits. All seven root-declared submodules stayed
  at their committed gitlinks and no nested submodule was initialized.
- Nothing irreversible occurred: no container build or registry write, no evidence bundle, no WORM
  upload, no GitHub approval-API call, no commit. Story 1.20 remains fail-closed — publication, both
  named durable approvals, immutable raw-evidence retention, and the A/B/C chain are all still open.

#### 2026-07-25 — Second clean Phase-1 pass and three pre-publication defects caught before the WORM lock

- The owner committed the previous Phase-1 record as `ed5af0f6` (documentation-only: one file, +73
  lines). That displaced `eb59649b` as a viable commit-A parent, so the protocol restarted against
  `ed5af0f6`. Verified first that the delta was inert: no non-`_bmad-output` path changed, the proof
  packet was byte-identical, and no test reads the story record, so the compiled and test surface was
  unchanged.
- Phase-1 passed clean on a single run again — a second consecutive first-attempt pass, which
  establishes the lineage as genuinely stable rather than one fortunate run. Identical counters to
  `eb59649b`: 77 identity-bound results, 9,202 cases, 9,076 passed, 0 failed/errors/not-run, exactly
  126 allowlisted deferred skips, complete Debug/source integration 279/279 in 1,581.334 seconds,
  live-sidecar 49/49, AD-11 exact, 14 packages at `999.1.20-proof.ed5af0f650a1`, and an empty Dapr
  conflict monitor. Gate root `tmp.kx5WDx9NDm`.
- Validating the owner's issue-324 records against the executable predicates before the gate could
  consume them found three defects, one of which would have aborted the protocol after the
  irreversible WORM lock:
  1. **Block 15 would have aborted after the WORM upload.** Its Story 1.16 transform required the
     literal `followup_review_recommended: true` to occur exactly once in the whole follow-up spec,
     but `spec-1-11-complete-projection-freshness-lifecycle.md` contained it twice — the real front
     matter flag at line 9 and the disposition prose at line 113 quoting the flag in backticks. The
     region has never executed: `f692f903` died at the adapter invocation roughly 130 lines earlier
     in the same block. Block 16 carries the identical transform to re-derive the expected spec, so
     both copies would have failed.
  2. **The publication-authority record would have failed block 13.** Its `authorized_at` of
     `2026-07-25T19:04:14Z` is local CEST written as UTC — 1.83 hours in the future — against the
     predicate `authorized_at <= checked_at`.
  3. **The Story 1.16 record still carried drafting placeholders** in `summary`,
     `findings_and_resolutions`, `verification`, and `residual_limitations`. Because the validator
     only tests `nonblank`, the placeholders would have passed and then been written verbatim into
     the permanently retained WORM bundle and appended to the follow-up spec by the transform,
     landing in commit A.
- Fixed (1) at both ends rather than only unblocking it: the disposition prose now reads
  ``flag `followup_review_recommended` remains `true` ``, and both transform copies were replaced
  with a front-matter-scoped resolution that locates the flag inside the YAML header instead of
  counting a whole-document literal. Verified by extracting the hardened logic and executing it
  against the real spec: it resolves the flag correctly, remains correct when a prose mention is
  deliberately re-added, and still fails closed when the front-matter flag is already resolved.
  Added `PacketFollowupSpecTransformResolvesFrontMatterFlagOnly` binding the absence of the legacy
  count guard, the presence of exactly two front-matter-scoped copies, and exactly one unresolved
  front-matter flag in the spec; the integrity class passes 7/7 and all 23 packet Bash blocks parse.
- Deliberately did not fix the block-15/16 limitation-ID `sort -u` versus `sort` asymmetry; it cannot
  fire against the committed approval-subject literal, and every packet edit costs a new candidate
  SHA plus a full re-gate. Recorded in `deferred-work.md` for the next packet change.
- Defects (2) and (3) are GitHub-side and require no commit; both records must additionally be
  rebound to the candidate SHA this correction produces.

#### 2026-07-26 — Saturated admin-index visibility oracle correction

- Candidate `e969e5889b5ac0855bbf6d32866dff9ea0221b01` passed AD-11, all eight focused
  capability blocks, the warning-free Release solution build, every configured Release assembly,
  and Admin UI E2E. Its first complete Debug/source integration run stopped fail-closed at 278/279
  in 1,610.855 seconds: `AdminCommandVisibilityTests` expected tenant `tenant-a`'s count to rise
  from 855 to 856, but it remained 855 for 30 seconds. The exact method then passed alone 1/1 in
  34.800 seconds; this diagnostic was not credited as closure evidence.
- A completely fresh detached run at the same candidate repeated the sole failure at 278/279 in
  1,601.230 seconds. This time the tenant count remained 854 instead of reaching 855. Both runs had
  an empty Dapr-conflict ledger, and neither reached package, container, WORM, approval, evidence
  commit, or migration operations.
- Root cause is the test oracle, not missing command completion: the durable admin activity index
  is globally capped at 1,000 entries. At capacity, inserting a new `tenant-a` command can evict an
  older `tenant-a` command, leaving the filtered tenant count unchanged even though the exact new
  command is present. The test now polls the bounded response for the newly submitted correlation
  ID and validates its tenant, domain, aggregate, and command-type identity.
- The corrected source-mode Debug build passed with zero warnings/errors. The renamed exact method
  passed 1/1 in 31.778 seconds against the already saturated persistent index. This is corrective
  working-tree evidence only; a new committed official-main candidate must restart the complete
  protocol from zero, and publication-authority comment `5082239874` cannot authorize the
  replacement SHA.

### Completion Notes

- The `7e34153d`/`a1afa56d` A/B chain is proven non-authorizing: its final-decision transform
  cannot leave skip mode at EOF. No C or migration-state edit was created. A stable trailing
  boundary and regression now make the next candidate structurally eligible, but all evidence
  and approvals must be rebound to that candidate before authorization.
- Authorizing-C preflight rejected the official `e25eb2d8`/`0d492e33` A/B chain before any
  migration mutation because the verifier's Decision-section resume anchor no longer existed
  in A. The regression now binds the transform to an evidence-packet heading that survives A.
- The correction is focused-green (new regression 1/1, packet-integrity class 8/8, complete
  Contracts assembly 763/763, Release build 0 warnings/errors, 23/23 Bash blocks parse), but it
  necessarily invalidates the old chain for closure. Story 1.20 remains fail-closed until a new
  committed candidate reruns all exact-SHA gates and obtains fresh human/external records,
  immutable evidence, and verified A/B/C.
- Candidate `eb59649b...` is the first in this lineage to pass the read-only Phase-1 exact-SHA gate on
  a single run, with the full Tier-3 source-topology assembly green at 279/279 and an empty conflict
  monitor. This establishes the candidate as gate-worthy but authorizes nothing: Closure Execution
  Order steps 7-11 (container publication, immutable evidence retention, both named owner approvals,
  and the A/B/C authorization chain) were deliberately not entered, so `final_decision` stays
  `still blocked`, `authorize_consumer_migration` stays `false`, and `status` stays `blocked`.
- The pre-gate paired-contract audit found both PR #330 corrections correctly in place and six
  further block-15/16 twins consistent, materially reducing the risk that the next post-WORM
  execution fails on a never-run contract. One latent `sort -u` versus `sort` asymmetry in the
  limitation-ID comparison is documented above and cannot fire against the current packet literal.
- Phase-1 evidence is retained outside the repository at gate root
  `/home/administrator/tmp-story-1-20/tmp.3JcRFJBxed` (4.3 GB; 248 evidence files, detached worktree
  still pinned at the candidate). A post-gate continuation must re-enter with that `GATE_ROOT` pinned
  and must first restore write permission on `evaluate-package-versions.proj` and
  `evidence/ad11-preflight.json`, which block 1 sets read-only.
- Recording constraint observed: this record is intentionally left uncommitted. Commit A must be the
  sole direct child of `tested_runtime_sha`, so any commit landing on `main` ahead of the A/B/C chain
  would displace `eb59649b` as the candidate and force a complete Phase-1 re-run.

- Candidate `f692f903...` produced the first fully green Phase-1 gate, the first digest-verified
  two-platform publication of this lineage, and the first irreversible seven-year WORM lock of a
  raw-evidence bundle, then stopped fail-closed inside the never-executed evidence-retention block.
  Two independent defects in never-run blocks were found and corrected: provider-adapter outputs
  assigned from bare `mktemp` against the adapter's non-overwrite contract, and an A/B/C verifier
  container smoke that omitted the publication smoke's JWT startup environment and used half its
  readiness budget. Both would have failed after the WORM lock and both owner approvals. No owner
  approval, A/B/C commit, or consumer migration followed; the `f692f903` artefacts are superseded
  while its WORM object remains permanently retained until 2033-07-26.
- Story remains fail-closed and non-authorizing. Runtime and test corrections in the candidate
  lineage are separately scoped prerequisite corrective work; they are not credited as
  implementation of this evidence-only story and do not grant owner approval.
- Candidate `0b12950f...` supplied a complete green pre-publication proof but is rejected for
  final closure because its frozen container command fails MSBuild argument parsing before
  publication. No registry tag was created. The corrected packet must become a new official-main
  candidate and restart every gate from zero with fresh SHA-bound authority records.
- Updated the proof packet with the current exact-SHA results and recorded a scoped
  corrective item in `deferred-work.md`.
- Package, container, provenance E2E, and owner-approval gates were not run after the
  reproducible live regression failure.
- The PR-gate console race is repaired without treating a rerun as acceptance evidence. The
  replacement candidate still requires a completely green PR gate and a fresh unchanged-SHA
  closure run before any publication or approval step.
- The candidate `15f79b58...` run remains rejected and produced no package/container publication.
  The Razor correction must merge through a new exact-head PR before the closure protocol restarts
  from a fresh detached checkout.
- The candidate `e4f5ad06...` run also remains rejected and produced no package/container
  publication. Its Admin MCP stop exposed a proof-contract defect, not a DW2 implementation
  authorization. A new merged exact SHA must rerun the full protocol from zero after the strict
  deferred-skip contract is reviewed.
- The local correction branch is not authorization evidence. Its affected unit suites passed, but
  its full source-topology diagnostic was rejected because of an unexpected skip. Story 1.20
  remains fail-closed until the corrected zero-unexpected-skip gate passes, the corrections merge,
  a fresh official-main SHA reruns every packet gate from zero, immutable raw evidence and artifact
  identities exist, both named approvals are durable, and A/B/C validate.
- Resolved all 15 adversarial review patches. The full Server and Testing assemblies pass, the
  Tenant bootstrap and conflict persistence focused proofs pass without skips, and the security
  fixture persists and reads back the exact runtime cutover marker. Story status remains `blocked`
  because code-review closure is not named owner approval or immutable authorization evidence.
- Resolved all 10 findings from the 2026-07-21 review of `bccc2560`: domain invocation now owns
  its validated timeout independently of host-wide HTTP resilience; disposable cutover state is
  snapshotted and restored; retry classifiers and unsafe-method behavior have deterministic tests;
  Tenant bootstrap requires a buffered terminal-success log; and conflict rejection has a compiled
  production DAPR persistence proof. Focused Server tests passed 45/45, deterministic retry-policy
  tests passed 12/12, the in-process conflict test passed 1/1, and the production DAPR
  live-sidecar persistence proof passed 1/1. xUnit test methods use `ConfigureAwait(true)` as
  required by xUnit1030, while fixture and non-test helper awaits retain `ConfigureAwait(false)`.
  This review closure does not satisfy the external Story 1.20 gates.
- At the 2026-07-21 corrective-working-tree stage, the user-requested Docker/Dapr unblock made the
  Redis chaos/tenant-bootstrap regression pass both its deterministic 4-test sequence and the
  complete 258-test source-topology assembly, and routed SignalR evidence outside the candidate
  checkout. Those results were non-authorizing while uncommitted. The corrections were subsequently
  committed in the lineage tested by candidate `440ff4cb...`; that later committed run is recorded
  separately below and still produced no publication, approval, or migration authority.
- Candidate `c6b72caa...` remains rejected after its 257/258 integration result. At that corrective
  working-tree stage, the hot-reload change passed three consecutive focused cycles and the complete
  class without unsafe POST retry. It was later committed as `440ff4cb...`, whose fresh exact-SHA run
  is recorded next; neither stage satisfies Story 1.16's named disposition or Story 1.20's durable
  owner approval.
- Exact-SHA gate run against committed candidate `440ff4cb...` (2026-07-22) passed the Release
  build, the Story 1.16 technical re-verification, all twenty-two other mandatory test lanes with
  zero unexpected skips, and the 14-package build+hash+consumer-validation gate. It did NOT obtain a
  clean result on the full Debug/source integration lane (28/269 timeout-signature failures) because
  a concurrent, unrelated `Hexalith.Works` Aspire session shared and contended for the same
  fixed-name Dapr app-ids and placement/scheduler/Redis infrastructure. Story 1.20 therefore remains
  fail-closed: the integration lane must be re-run in isolation, and the human-only gates (named
  Story 1.16 disposition, named EventStore-owner proof approval, release-owner authority record,
  immutable/WORM raw-evidence upload, and the A/B/C authorization chain) remain outstanding.
- The 2026-07-22 DCP-stop diagnosis is now superseded as an open technical blocker. A token-gated
  Development-only application shutdown gives the restart proof an authoritative terminal state,
  the clean-store marker lease lets every Aspire fixture start without pre-seeded global state, and
  the corrected complete integration assembly passes 278/278. The next step is a new committed
  candidate and full exact-SHA rerun; named Story 1.16 disposition, EventStore and release-owner
  approvals, immutable evidence, publication, and A/B/C remain human/external blockers. Story
  status therefore stays `blocked` and sprint tracking stays `in-progress`.
- Candidate `4d130efb...` passed its warning-free Release build and complete Debug/source
  integration assembly (278/278, zero skipped, 1,568.556s), but the exact gate rejected it after
  the Dapr monitor independently classified the two PIDs in one gate-owned `tenants` registration.
  The row-level ownership correction now treats a CLI/sidecar pair as one Dapr registration while
  preserving fail-closed rejection when neither live member belongs to the gate. The candidate must
  be recommitted and every exact-SHA gate rerun; no publication or authorization followed.
- Candidate `9cbefb31...` passed every pre-publication gate, including 9,072/9,198 passing test
  cases with exactly 126 allowlisted skips and the complete 278/278 source-topology lane. Its
  authorized container operation failed before registry write because restore did not create the
  two Alpine RID-specific assets targets required by `publish --no-restore`. The packet now binds
  the same multi-RID property into restore and publish, but this working-tree correction is not an
  exact candidate: it must be committed and the full protocol and human records restarted.
- Applied the user-approved direct corrections for the ten findings added at `014bd00a...`; all
  focused changed-surface gates and both live DAPR proofs pass. The complete Server assembly still
  has 11 isolated logging-assertion failures, so this corrective pass is not a green exact-SHA gate.
- Story remains `blocked` and non-authorizing after landed commit `e7629a51...`. No package or
  container publication, named approval, evidence A/B/C mutation, or consumer migration occurred.
- Candidate `e969e588...` remains rejected after two independent 278/279 exact-SHA integration
  results reproduced the saturated admin-index count-oracle defect. The exact-correlation
  visibility correction has focused working-tree proof only, so Story 1.20 remains fail-closed and
  every exact-SHA, publication, immutable-evidence, owner-approval, and A/B/C gate must restart on
  the replacement candidate produced by this correction.

## File List

This development record spans the evidence-only story documents and the separately scoped
prerequisite corrective-work stream above. Listing a runtime/test path here records branch
traceability; it does not reclassify that path as a Story 1.20 implementation deliverable.

- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-owner-approved-parity-closure-and-runtime-pin-plan.md`
- `_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md`
- `_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json`
- `_bmad-output/implementation-artifacts/1-20-deferred-xunit-skip-allowlist.json`
- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `docs/guides/configuration-reference.md`
- `src/Hexalith.EventStore.AppHost/Program.cs`
- `src/Hexalith.EventStore/Program.cs`
- `src/Hexalith.EventStore/Extensions/ApplicationRuntimeProofEndpoints.cs`
- `src/Hexalith.EventStore.Admin.Cli/Commands/Config/ConfigCompletionCommand.cs`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Components/CounterCommandForm.razor`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Components/CounterHistoryGrid.razor`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Components/CounterValueCard.razor`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Pages/NotificationPattern.razor`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Pages/SilentReloadPattern.razor`
- `tests/Hexalith.EventStore.Admin.Cli.Tests/Commands/Config/ConfigCompletionCommandTests.cs`
- `tests/Hexalith.EventStore.Admin.Cli.Tests/ConsoleTestCollection.cs`
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/ProofPacketValidatorIntegrityTests.cs`
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/ProofPacketDaprConflictProcessContractTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/QueryResponseProvenanceE2ETests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/AdminCommandVisibilityTests.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/NamedProjectionDispatchLiveSidecarTests.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs`
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs`
- `src/Hexalith.EventStore.Server/Configuration/ValidateIdempotencyAdmissionOptions.cs`
- `src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs`
- `src/Hexalith.EventStore.Server/DomainServices/DomainServiceHttpClientBuilderFilter.cs`
- `src/Hexalith.EventStore.Server/DomainServices/DomainServiceException.cs`
- `src/Hexalith.EventStore.Server/DomainServices/DomainServiceOptions.cs`
- `src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj`
- `src/Hexalith.EventStore.Testing/Fakes/TestServiceOverrides.cs`
- `src/Hexalith.EventStore.Testing/Fakes/NoOpProjectionActivationOutbox.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/ChaosResilienceTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbeTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/ConcurrencyConflictStatusPersistenceE2ETests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/TenantBootstrapHealthTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/EventStore/ConcurrencyConflictIntegrationTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/EventStore/ApplicationRuntimeProofEndpointTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractTestCollection.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractTestFixture.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractHttpResilience.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireContractHttpResilienceTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireFixtureResilienceTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireProjectionFaultTestCollection.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspireProjectionFaultTestFixture.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspirePubSubProofTestCollection.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/AspirePubSubProofTestFixture.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/KeycloakAuthFixture.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyCollection.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/AspireTopologyFixture.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolCutoverPolicy.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolCutoverPolicyTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolTestLease.cs`
- `tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolTestLeaseTests.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Commands/ConcurrencyConflictStatusPersistenceLiveSidecarTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Configuration/EventStoreServerServiceCollectionExtensionsTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprDomainServiceInvokerTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj`
- `tests/Hexalith.EventStore.Testing.Tests/Fakes/TestServiceOverridesTests.cs`

## Change Log

| Date | Phase | Test-method delta | Verification | File-list reconciliation |
| --- | --- | ---: | --- | --- |
| 2026-07-26 | Third authorizing-C preflight rejection + nested sprint-comment correction | `+1` test method / `+1` case | Official A/B ancestry was exact (`ec0d35a0...` → `bf0ce016...` → `e0949996...`), but the immutable sprint transform matched unindented blocker comments while the YAML stores them with two-space mapping indentation; RED reconstruction exited 1 for every possible C. GREEN: corrected transform execution passes against the actual B-state sprint file; focused regression 1/1; complete packet-integrity class 10/10; Release build 0 warnings/errors; all 23 Bash blocks parse. | Updated the packet verifier, integrity test, Story 1.16 reset, and this record. Preserved Story `blocked` / sprint `in-progress`; no C or migration mutation occurred, and the prior A/B commits remain non-authorizing history. |
| 2026-07-26 | Reproducible saturated admin-index visibility-oracle correction | renamed `1` method / `0` net cases | RED: two clean exact-SHA runs at `e969e588...` each failed only `AdminCommandVisibilityTests` at 278/279 because the tenant-filtered count stayed one below the impossible `baseline + 1` expectation while the 1,000-entry global index was saturated. GREEN: the corrected test polls for the exact submitted correlation ID and validates its identity; Debug/source build 0 warnings/errors and focused live method 1/1 in 31.778s against the saturated store. | Added the admin visibility test path and recorded both rejected gate roots. Preserved Story `blocked` / sprint `in-progress`; no publication occurred, and comment `5082239874` must be replaced for the new candidate SHA. |
| 2026-07-26 | Second authorizing-C preflight rejection + final-section boundary correction | `+1` test method / `+1` case | Official A/B ancestry was exact (`49832991...` → `7e34153d...` → `a1afa56d...`), but the immutable transform set `skip_final_section=1` at the packet's last heading and therefore exited 1 at EOF for every possible C. GREEN: added retained `## Authorization Record Boundary`; focused regression and complete packet-integrity verification pass; Story 1.16 reset to its fail-closed pre-A state. | Updated the packet, integrity test, Story 1.16 spec, and this record. Preserved Story `blocked` / sprint `in-progress`; no C or migration mutation occurred, and the prior A/B commits remain non-authorizing history. |
| 2026-07-25 | Authorizing-C preflight rejection + evidence-packet anchor correction | `+1` test method / `+1` case | Official A/B ancestry was exact (`38f85086...` → `e25eb2d8...` → `0d492e33...`), but RED proved the immutable C transform waited for the runtime-only `### Scoped corrective item` heading that A had removed, so every possible C failed its END guard. GREEN: resume at retained `## Prerequisite And Review Ledger`; new regression 1/1; complete `ProofPacketValidatorIntegrityTests` 8/8; complete Contracts assembly 763/763; Release build 0 warnings/errors; all 23 packet Bash blocks parse. | Updated the packet anchor and integrity test, reset the Story 1.16 follow-up spec to its fail-closed pre-A state, and recorded this restart boundary. Preserved Story `blocked` / sprint `in-progress`; the prior A/B commits remain non-authorizing history and a new candidate requires a complete exact-SHA and human-approval restart. |
| 2026-07-25 | Second single-run Phase-1 pass (`ed5af0f6`) + front-matter-scoped follow-up transform correction | `+1` test method / `+1` case | Candidate `ed5af0f6` (docs-only child of `eb59649b`; packet byte-identical, no source drift): Phase-1 clean on the FIRST run again — 77 results, 9,202 cases, 9,076 passed, 0 failed/errors/not-run, exactly 126 allowlisted skips, integration 279/279 in 1,581.334s, live-sidecar 49/49, AD-11 exact, 14 packages at `999.1.20-proof.ed5af0f650a1`, conflict monitor empty. RED (caught statically, pre-publication): the Story 1.16 transform in blocks 15 AND 16 aborted unless `followup_review_recommended: true` occurred exactly once document-wide, but `spec-1-11` carried it twice (front matter line 9 + disposition prose line 113) — block 15 runs AFTER the irreversible WORM lock and the region had never executed. Also caught the publication-authority `authorized_at` being local CEST labelled `Z` (+1.83 h future vs `authorized_at <= checked_at`) and four surviving placeholder strings in the Story 1.16 record that `nonblank` would have passed straight into the WORM bundle and commit A. GREEN: prose reworded; both transform copies now resolve the flag inside the YAML front matter; hardened logic executed against the real spec (resolves correctly, immune to a re-added prose mention, still fails closed when already resolved); `ProofPacketValidatorIntegrityTests` 7/7; 23/23 Bash blocks parse; `git diff --check` clean. | Updated the proof packet (both transforms), `spec-1-11` prose, the integrity test, `deferred-work.md`, and this record. Preserved `blocked` / sprint `in-progress`. The `sort -u` vs `sort` limitation-ID asymmetry was deliberately deferred rather than spending a dedicated re-gate. Both issue-324 records must be rebound to the candidate SHA this commit produces. |
| 2026-07-25 | Pre-gate paired-contract audit + first single-run Phase-1 pass (candidate `eb59649b`) | `+0` (read-only verification; no source change) | Static audit BEFORE running: both PR #330 fixes verified in place (4 adapter `--output` sites directory-scoped + `test ! -e` guarded; verifier smoke matches publication smoke on the four `Authentication__JwtBearer__*` vars and the 180-poll budget) plus six untouched block-15/16 twins consistent (retention, WORM schema v2, bundle archive, manifest/child-config/platform set, GitHub `jq -j` + `body_sha256`, and derived-vs-hardcoded capability/limitation IDs matching exactly at 9/32 with no duplicates). Packet integrity 6/6; 23/23 blocks `bash -n`. GATE: Phase-1 clean on the FIRST run — AD-11 exact (SDK 10.0.302 / ASP.NET + runtime 10.0.10); 77 identity-bound results, 9,202 cases, 9,076 passed, 0 failed/errors/not-run, exactly 126 allowlisted skips in their frozen distribution; complete Debug/source integration 279/279, 0 skips, 1,573.534s; live-sidecar 49/49; Release build 0W/0E; 14-package build/validate/consumer/tool-install/SHA-256 at `999.1.20-proof.eb59649b29a0`; Dapr conflict monitor empty; candidate identity unchanged before and after every gate. | No repository file changed by the gate (read-only against the committed candidate); evidence retained at gate root `tmp.3JcRFJBxed`. This story record is intentionally left UNCOMMITTED so `eb59649b` stays eligible as commit A's sole direct parent. Preserved `blocked` / sprint `in-progress`; steps 7-11 not entered, so no publication, WORM upload, owner approval, or migration authority exists. One latent block-15/16 `sort -u` vs `sort` limitation-ID asymmetry logged for a future packet pass. |
| 2026-07-25 | Exact-SHA gate + first WORM lock; adapter-output and verifier-smoke corrections | `+2` test methods / `+2` cases | Candidate `f692f903...`: Phase-1 clean on run 3 (77 results, 9,200 cases, 9,074 passed, 0 failed, exactly 126 allowlisted skips, integration 279/279 in 1,584.878s, live-sidecar 49/49, 14-package hash); runs 1-2 failed only on isolated-passing Tier-3 flakes with an empty Dapr conflict monitor. Publication green after registering `qemu-aarch64` emulation: index `sha256:bad8c4fa...`, exactly `linux/amd64`+`linux/arm64`, both smokes. Bundle `sha256:e0cbfb2c...` WORM-locked (version `2026-07-25T15:25:17.4330510Z`, retention `2033-07-26`). RED: block 15 failed closed because adapter `--output` paths came from bare `mktemp` against the adapter's `test ! -e` contract (3 sites + 1 unguarded target); owner review found the A/B/C verifier smoke omitting the four `Authentication__JwtBearer__*` settings and polling 90s vs 180s. GREEN: both corrected; `ProofPacketValidatorIntegrityTests` 6/6, 23/23 Bash blocks parse, `git diff --check` clean. | Updated the proof packet, its integrity test, and this record. Preserved `blocked` / sprint `in-progress`; a replacement committed SHA must rerun all gates and obtain replacement SHA-bound human records. |
| 2026-07-24 | Multi-arch publish method (`/t:PublishContainer`) + package-log corrections | `+0` methods / `+3` assertions | Validated on working image `bcab5253`: `/t:PublishContainer` emits persistent per-platform tags → republished index `sha256:b83dd2ce...` passed child-config + both smokes + `docker pull --platform` amd64/arm64. `literal-package-inventory.log` now non-empty on success → raw-evidence bundle (block 14) built (sha256 `ccc7ac72...`). `ProofPacketValidatorIntegrityTests` 4/4. | Updated the proof packet + integrity test + this record. Preserved `blocked` / sprint `in-progress`; a replacement committed SHA must rerun all gates and obtain replacement SHA-bound human records. |
| 2026-07-24 | First successful container publish + BOM digest-capture correction | `+0` methods / `+3` assertions | Candidate `f0a72928...`: full Phase-1 gate GREEN (source topology 278/278 after one transient-flake re-run, live-sidecar 49/49, 9,072 passed / exactly 126 allowlisted skips, 14-package build+SHA-256). Container publish SUCCEEDED (OCI index `sha256:fbb5664f...`, exactly `linux/amd64`+`linux/arm64`). RED: post-push digest-identity check failed on a UTF-8 BOM from the capture target's `WriteLinesToFile Encoding="UTF-8"`. GREEN: capture target now writes `ASCII` and the read strips any BOM; `ProofPacketValidatorIntegrityTests` 4/4. | Updated only the proof packet and its integrity test (+ this record). Preserved `blocked` / sprint `in-progress`; a replacement committed SHA must rerun all gates and obtain replacement SHA-bound human records; the `quarantine-proof-f0a72928...` tag is superseded. |
| 2026-07-24 | Exact-SHA gate pass and restore multi-RID graph correction | `+0` test methods / strengthened existing case | Candidate `9cbefb31...`: 77 XML results, 9,072 passed, exactly 126 allowlisted skips, 0 failed/errors/not-run; complete source topology 278/278, 0 skipped, 1,595.887s; Release build 0 warnings/errors; exact 14-package and consumer/tool gates passed; Dapr conflicts empty. RED: authorized `publish --no-restore` stopped with `NETSDK1047` because restore lacked both `linux-musl-*` target graphs; exact registry tag remains absent. GREEN: the packet gives restore and publish the identical single-argument RuntimeIdentifiers value; direct restore produced both RID-specific assets targets, focused/integrity tests passed 1/1 and 4/4, and every Bash block passed `bash -n`. | Updated only the proof packet, its existing integrity test, and this story record. Preserved `blocked` / sprint `in-progress`; a replacement committed SHA must rerun all gates and obtain replacement SHA-bound human records. |
| 2026-07-23 | Exact-gate Dapr pair-ownership correction | `+0` test methods / strengthened existing case | Candidate `4d130efb...`: Release and focused lanes passed; complete source topology 278/278, 0 skipped, 1,568.556s. RED: monitor recorded the gate-owned `tenants` CLI/sidecar pair as external during fixture turnover and stopped before package/publication. GREEN pending: executable process-contract regression now requires either owned member to own the logical row while a wholly external live row remains rejected. | Updated the proof packet, its existing Dapr process-contract test, and this story record only. Preserved `blocked` / sprint `in-progress`; a replacement committed SHA must restart the protocol. |
| 2026-07-23 | Exact-SHA pre-publication pass and Alpine multi-RID packet correction | `+1` test method / `+1` case | Candidate `0b12950f...`: 77 XML results, 9,071 passed, exactly 126 allowlisted skips, 0 failed/errors/not-run; complete source topology 278/278; live-sidecar 49/49; Release build 0 warnings/errors; exact 14-package consumer/tool gate passed. RED: authorized publication command stopped before push with `MSB1006` on the unescaped RID separator; registry tag absent. GREEN: property evaluation preserves both corrected `linux-musl-*` lists as single values; packet-integrity regression pending committed-candidate run. | Updated only the proof packet plus its existing integrity-test and story-record paths. Preserved `blocked` / sprint `in-progress`; invalidated the old SHA-bound publication authority for any replacement candidate. |
| 2026-07-23 | Clean-store writer cutover, restart, and Dapr-monitor unblock | `+5` test methods / `+5` cases | RED: clean detached `8fe161c0...` could not produce a full integration result without a pre-seeded writer marker; first corrective full run isolated one DCP-stop failure at 274/275. GREEN: endpoint/lease/cutover 19/19; restart provenance 1/1; final complete Debug/source assembly 278/278, 0 skipped, 0 warnings/errors, 1,613.834s; packet integrity/monitor contract 4/4; no Dapr/process/Redis-marker residue. | Added the shared atomic marker lease, Development/token-gated graceful shutdown, fixture integration and regressions, and race-safe exact-gate Dapr ownership detection. Recorded only corrective working-tree evidence; preserved `blocked` / sprint `in-progress` and every external authorization gate. |
| 2026-07-23 | Code-review chunk 1 patch application: production runtime and unit tests | `+8` test methods / `+10` cases | Release builds: Server.Tests and Testing.Tests 0 warnings/errors. Focused xUnit v3: registration 20/20, invoker 38/38, testing overrides 2/2. Complete assemblies: Server 2,859 passed / 25 existing skips / 0 failed; Testing 152/152. | Applied all 14 patch findings, retained the one pre-existing deferred item, added the extracted no-op outbox and idempotency validator paths, and preserved `blocked` / sprint `in-progress`. |
| 2026-07-22 | Integration-lane isolation + root-cause after Redis/placement clean (candidate `440ff4cb...`) | `+0` (read-only investigation; no source change) | After stopping the concurrent loop, `FLUSHALL`-ed the 1.94 GB shared Redis and restarted `dapr_placement`/`dapr_scheduler`; a pristine full-assembly re-run reduced 28 failures to a single-rooted cascade at `AspireContractTestFixture.RestartEventStoreWithClearedHandlerQueryTypesStateAsync` ("Failed to stop resource"). Root cause = Aspire-DCP/daprd resource-stop flake (infinite actor graceful-shutdown timeout + fixed-name actors on shared placement/scheduler), NOT a candidate defect: root test + cascaded neighbours PASS 5/5 and 1/1 in ISOLATION; `440ff4cb` leaves `AspireContractTestFixture.cs`/`QueryResponseProvenanceE2ETests.cs` unchanged; failure also present in run-1 before any restart and at pristine Redis. | No repository file changed; evidence under the scratchpad proof root. Integration full-assembly gate blocked by the ledgered Tier-3 DCP-stop-cascade constraint (needs finite daprd shutdown timeout / per-collection app-id isolation or dedicated Dapr infra), not by `440ff4cb`. Story stays `blocked`; human-authority gates remain open. |
| 2026-07-22 | Exact-SHA closure gate run (Closure Execution Order steps 3-6) against committed candidate `440ff4cb36a9ea1446024f3906c132b0398e881f` | `+0` (read-only verification; no source change) | PASS: Release solution build 0W/0E; 22/23 mandatory lanes green with exactly 126 allowlisted skips / 0 unexpected; Story 1.16 technical re-verification (LiveSidecar 49/49, Server 2849/2874, Contracts 756/756); 14-package build+SHA-256+consumer-validation. INCONCLUSIVE at the time: full Debug/source `IntegrationTests` 241/269 (28 timeout-signature failures) from a concurrent, unrelated `Hexalith.Works` Aspire session contending for the shared `eventstore`/`eventstore-admin` Dapr app-ids and placement/scheduler/Redis (root cause later isolated — see row above). Container step 7 not entered. | No repository file changed (verification-only against committed HEAD); evidence retained under the scratchpad proof root. Story remains `blocked`; all human-authority gates remain open. |
| 2026-07-22 | Exact-gate hot-reload readiness correction after rejected candidate `c6b72caa4ed90ea55a29644f0e40a0e5c44cf791` | `+4` test methods / `+11` deterministic cases | RED: exact Debug/source integration assembly 257/258; repeated direct-health attempt still failed 1/1 after `/health` returned 200. GREEN after review patches: source-mode Debug build 0 warnings/errors; readiness parser/polling 11/11; formerly failing method 3/3 across fresh topologies; complete `HotReloadTests` 3/3 in 117.017s. | Added the hot-reload contract-test path plus the readiness helper and deterministic test paths. The correction proves EventStore-to-sample Dapr invocation unavailable after stop and ready after start without retrying command POSTs. Exact commands/artifact hashes are bound in the proof packet. Story remains `blocked`; a new clean candidate must restart every exact gate. |
| 2026-07-21 | Docker/Dapr exact-gate unblock on official-main base `4cb7738d6cfad8a9a99638644ac5de77f902245e` | `+0` | RED: deterministic Redis-chaos/bootstrap sequence 3/4; GREEN: 4/4 in 97.347s. SignalR external-evidence proof 1/1 in 187.403s. Complete patched Debug/source integration assembly 258/258, zero skipped, in 1,450.691s. Integration project source-mode Debug build: 0 warnings/errors. Proof-packet integrity 3/3; all fenced Bash passed `bash -n`. | Added the Redis chaos harness, SignalR runtime-proof evidence boundary, and proof-packet harness paths. Story remains `blocked`; the working-tree corrections require a new committed exact candidate and a full restart of the protocol. |
| 2026-07-21 | Ledger adoption baseline for the user-approved direct Story 1.20 corrective pass at `014bd00a9ef6d3eac2e4900feedbedc093fab188` | `+0` (planned `+6..+9`) | Release builds passed with 0 warnings/errors. Runner discovery: Server `2560` methods (`DaprDomainServiceInvokerTests=28`, `EventStoreServerServiceCollectionExtensionsTests=7`); Integration `234` methods (`TenantBootstrapHealthTests=1`, `ConcurrencyConflictIntegrationTests=11`). Commands: `dotnet exec tests/Hexalith.EventStore.Server.Tests/bin/Release/net10.0/Hexalith.EventStore.Server.Tests.dll -list methods -noLogo`; `dotnet exec tests/Hexalith.EventStore.IntegrationTests/bin/Release/net10.0/Hexalith.EventStore.IntegrationTests.dll -list methods -noLogo`. | Current adoption delta `0/0` paths against `014bd00a...`; the existing File List remains the legacy pre-adoption traceability inventory. Story remains `blocked` / sprint `in-progress`; this phase cannot authorize migration. |
| 2026-07-21 | User-approved direct closure of the ten review findings; externally landed as `e7629a51f241442259dda98555db026f34bfdc31` | `+3` methods (Server `2560` to `2563`; Integration `234` to `237`) | Zero-warning Release builds: Server, source-topology Integration with `UseHexalithProjectReferences=true` and serial `-m:1`, and restored default package-mode Integration. Focused results: Server 15/15; package-mode Integration 11/11; live DAPR conflict 1/1; source-topology tenant bootstrap 1/1. Full Server: 2,836 passed, 11 existing source-generated-logging assertion failures, 25 frozen skips, total 2,872; remains non-authorizing. | Reconciled all 14 paths in `014bd00a...e7629a51`; added the four previously absent runtime/test paths to the cumulative File List. Story remains `blocked` / sprint `in-progress`; no migration or publication authorized. |

### Legacy narrative

- 2026-07-16: Recorded the failed exact-SHA completion attempt and kept Story 1.20
  fail-closed pending a scoped lifecycle-cleanup fix, remaining review disposition, release
  identity gates, and named owner approval.
- 2026-07-17: Reconciled current-HEAD evidence: lifecycle and AD-11 pass; corrected the
  source-topology proof harness; routed the reproducible stale-registration/query-provenance
  blocker to existing Story 2.7; retained all release and migration guards.
- 2026-07-17: Applied all 15 findings from proof-packet review chunk 1: GitHub role-bound
  approvals, exact durable/raw evidence inventories, semantic A/B/C verification, live registry
  re-query, verified-C consumer pins, complete test discovery, and reconciled Story 2.7 status.
- 2026-07-19: Applied all 18 findings from the new proof-packet review chunk: official-main
  reachability, zero-skipped and identity-bound complete test evidence, WORM retention,
  deterministic evidence-commit A, re-derived AD-11 and release prerequisites, actual OCI child
  configuration checks, and digest-pinned health smoke on both approved platforms.
- 2026-07-19: Applied all 16 adversarial follow-up findings: provider-adapter WORM proof and
  seven-year authorization retention, current-authority supersession, fixed xUnit identities and
  completeness, exact prerequisite/evidence inventories, dual-mode AD-11 evaluation, retry-safe
  Story 1.16 disposition, tail-safe authorization reconstruction, and executable mutation tests.
- 2026-07-19: Repaired two execution-blocking proof defects found by the actual closure run: added
  the missing authenticated immutable-blob adapter and aligned both xUnit validators with the
  real xUnit v3 `<assemblies>/<assembly>` result schema.
- 2026-07-19: Corrected the live retry-ledger convergence proof to preserve unrelated terminal
  work in the same shard while requiring the completed aggregate's retry item to be removed.
- 2026-07-19: Realigned the reusable release-workflow execution SHA with the root-declared
  `Hexalith.Builds` dependency after the concurrent submodule bump.
- 2026-07-19: Isolated the live-sidecar Dapr app identity and added a conflicting-topology
  preflight after the closure run killed an unrelated Aspire session's EventStore sidecars and
  subsequently observed stale `sample` / `tenants` registrations.
- 2026-07-19: Made the provenance convergence probe enforce a per-request timeout shorter than
  its outer polling deadline while retaining the last response or timeout diagnostic.
- 2026-07-19: Removed process-wide console mutation from the completion-command tests and made
  the remaining `ConsoleTests` collection non-parallel with all other collections after the PR
  gate exposed concurrent `StringWriter` corruption.
- 2026-07-19: First preserved the frozen DW2 red phase while repairing Story 1.20's contradictory
  zero-skip gate for the exact eight committed Admin MCP scaffold names and reasons.
- 2026-07-19: Extended that repair after candidate `689f71bf...` exposed the next known deferred
  lane. The validator now permits only the exact 126 committed red-phase cases across the six
  bound DW1/DW2/DW4/DW5/DW6/DW9 lanes and rejects all manifest, identity, reason, count, digest,
  assembly, evidence-name, or unexpected-skip drift.
- 2026-07-20: Repaired cross-cutting no-sidecar overrides, shared Aspire topology isolation,
  disposable writer-protocol cutover, bounded domain invocation, unsafe POST retry, and conflict
  status identity propagation as separately scoped prerequisite corrective work. The diagnostic
  source-topology run passed 235/236 but its Tenant bootstrap observation skip is not allowlisted,
  so the gate rejected the run and authorization remains blocked pending a zero-unexpected-skip
  rerun, merge, and fresh exact-SHA closure run.
- 2026-07-20: Resolved all 15 adversarial review findings with bounded cutover retry and exact
  persisted marker readback, structured domain timeout enforcement, order-independent no-sidecar
  overrides, complete fake-outbox cancellation coverage, exact conflict identity assertions, and
  deterministic persisted Tenant bootstrap verification. Review closure does not change the
  fail-closed Story 1.20 status.
- 2026-07-19: Repaired the Sample Blazor UI's .NET 10 Razor control-flow markup transitions after
  the exact-SHA proof correctly stopped its Sample test-project build before publication.
- 2026-07-21: Applied all 10 patches from the review of landed corrective commit `bccc2560`,
  including production timeout isolation, disposable Redis-state restoration, persisted DAPR
  conflict proof, terminal bootstrap verification, and deterministic retry behavior. Retained the
  fail-closed story and sprint states because external evidence, exact-runtime, and named-approval
  gates remain outstanding.


## Migrated epic acceptance criteria

**Given** parity closure begins
**When** prerequisites and review authority are revalidated
**Then** Story 1.2 and Stories 1.14–1.19 are complete and reviewed, Story 1.16 has its exact-runtime follow-up approval, and every compatibility decision and accepted limitation is recorded
**And** stale status text or historical blocked packets cannot substitute for current evidence.

**Given** the final capability matrix is evaluated
**When** erasure, batching, lifecycle/provenance, duplicate/out-of-order delivery, rebuild equivalence, cursor compatibility, asynchronous persistence, multiple projections per domain, and cross-cutting compatibility are classified
**Then** every row is exactly `available` or the overall decision remains `still blocked`
**And** no partial migration authority is possible.

**Given** a candidate runtime is selected
**When** exact-SHA gates execute from a clean detached checkout
**Then** the same 40-hex source commit is present before and after all build, test, persisted-path, package, and container gates and satisfies the exact AD-11 security baseline
**And** mock-only, HTTP-only, dirty-tree, mismatched-runtime, unexpected-skip, or failed production-path evidence cannot close a row.

**Given** release identities are frozen under AD-22
**When** package and container artifacts are validated
**Then** all 14 approved NuGet packages share exact version `999.1.20-proof.fa2d1c9910f8` with byte-level SHA-256 evidence
**And** `registry.hexalith.com/eventstore@sha256:523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87` resolves to exactly `linux/amd64` and `linux/arm64` and maps back to the tested source SHA.

**Given** exact-SHA evidence and artifact identities exist
**When** the closure packet is reviewed
**Then** the hybrid evidence manifest, WORM-retained raw bundle, approval subject, limitations, rollback guidance, and durable EventStore/release-owner sources are independently hash-bound
**And** evidence preparation or publication authority never substitutes for owner approval of consumer migration.

**Given** evidence commit A, pointer-only commit B, and authorizing commit C are created
**When** the executable ancestry and mutation-boundary verifier runs
**Then** A is the evidence-only child of the tested runtime, B changes only the documentation pointer to A, and C changes only the verified decision, migration, story, Epic, and tracker fields
**And** any identity, ancestry, file-mode, evidence, approval, or prerequisite mismatch retains the fail-closed state.

**Given** the named EventStore and release owners approve the exact evidence subject
**When** authorizing commit C passes every gate
**Then** the packet records `final_decision: available` and `authorize_consumer_migration: true`
**And** the approved source SHA, package hashes, container digest, accepted limitations, and rollback boundary remain immutable inputs to consumer verification.

**Given** a consumer such as Parties evaluates the handoff
**When** it chooses source, package, or container consumption
**Then** it verifies its gitlink and checkout or exact package/container identities against the approved packet before deleting rollback infrastructure
**And** EventStore approval does not itself modify the consumer repository, change its pin, or authorize deployed-runtime parity claims.

## Prior builds


### spec-1-20-add-github-approval-login.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-20-add-github-approval-login.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 1.20's committed GitHub approval-role allowlist currently has empty arrays for every recognized role. The exact-SHA gate therefore fails closed even when a legitimate repository owner submits a durable approval record.

**Approach:** Add the authenticated repository user's GitHub login, `jpiquot`, once to each of the four existing role arrays. Preserve the allowlist schema, repository identity, role-key set, and all fail-closed validation behavior.

## Boundaries & Constraints

**Always:** Keep the JSON syntactically valid; retain schema `hexalith.eventstore.github-approval-role-allowlist/v1`; retain repository `Hexalith/Hexalith.EventStore`; keep exactly the roles `eventstore_owner`, `release_owner`, `architecture_owner`, and `story_1_16_reviewer`; place `jpiquot` exactly once in every role array; leave existing Story 1.20 packet, story, sprint-status, and submodule changes untouched.

**Ask First:** Any role-key addition or removal; authorization of a different login; changes to proof-packet gate logic; staging, committing, or running the full exact-SHA product gate.

**Never:** Infer additional authorized users; weaken non-empty, uniqueness, login-format, repository, or role-key validation; mark Story 1.20 available or authorize consumer migration; rewrite or revert unrelated working-tree changes.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Authorized login | Authenticated GitHub login is `jpiquot`; all four role arrays are empty | Every role array becomes `["jpiquot"]` | Stop if the authenticated login differs |
| Gate schema validation | Updated allowlist is evaluated by the packet's `jq` predicate | Schema, repository, exact key set, non-empty arrays, uniqueness, and login format all pass | Preserve fail-closed behavior on any mismatch |
| Existing worktree changes | Story packet and submodule changes already exist | Only the allowlist receives the authorization edit | Do not stage, revert, or rewrite unrelated changes |

</frozen-after-approval>

## Code Map

- `_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json` -- source of authorized GitHub logins for Story 1.20 approval roles.
- `_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md` -- embeds the fail-closed validator and binds fetched GitHub approval records to the allowlist.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json` -- add `jpiquot` once to all four existing arrays so GitHub records authored by this login can satisfy each role check.

**Acceptance Criteria:**
- Given the four recognized approval roles, when the allowlist is read, then each role contains exactly the single login `jpiquot`.
- Given the updated file, when the packet's schema and role predicate runs, then it exits successfully without weakening any check.
- Given the pre-existing dirty working tree, when the change is complete, then no Story 1.20 packet field, sprint status, or submodule state has been altered by this task.

### Review Findings

_Code review 2026-07-17 of committed range `a9718a21..ea6ce49b` (layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor). AC1 (exact membership), AC2 (packet predicate), and the identity check were replayed and pass; the findings below are what remains._

- [x] [Review][Decision] Committed range falsifies the spec's isolation contract — commit `ea6ce49b` bundled the allowlist edit with 7 `references/` submodule bumps and this spec file, and `ba203bde` (Directory.Packages.props) also postdates `baseline_commit` `a9718a21`; Verification commands 4 and 5 therefore fail permanently at HEAD (replayed: 10 changed tracked paths, empty untracked set), command 3 has no exit-code predicate (vacuously passes), commands 4–5 are cwd-dependent, and AC3 ("no submodule state altered") is false in the committed record. The "Ask First: staging, committing" boundary has no recorded approval (consistent with the concurrent auto-commit loop absorbing worktree state; all submodule moves are fast-forward and the commit is owner-authored). **Resolved 2026-07-18: owner ratified the committed state; Verification section restated against the immutable story commit (root-pinned, exit-code-asserted); logged in the Spec Change Log.**
- [x] [Review][Decision] Exact-membership (anti-over-authorization) guard exists only in this spec's manual Verification command 2 — the operative packet validator (`1-20-owner-approved-parity-closure-proof-packet.md` allowlist predicate and per-record `index($login)` membership check) accepts any non-empty, unique, valid-format login arrays, and no CI, test, or script consumes the allowlist; a silently appended valid-format login would be honored by the gate. Hardening the packet is "Ask First" (gate logic), so the owner must choose. **Resolved 2026-07-18: owner approved hardening the packet — exact four-role membership pinned in both operative validators (candidate gate and evidence-commit-A re-check).**
- [x] [Review][Patch] Local `PackageVersion Update` silently pins `Microsoft.Extensions.TimeProvider.Testing` 10.7.0 below the Builds-central 10.8.0 (`references/Hexalith.Builds/Props/Directory.Packages.props:212`), violating the Builds-owns-global-versions invariant with no check observing the divergence [`Directory.Packages.props:31`] **Fixed 2026-07-18: local override removed; central 10.8.0 now resolves (restore-verified).**
- [x] [Review][Defer] Commit `ba203bde` is unbuildable in isolation — `Update` with no central definition until `ea6ce49b` bumps Builds to `cfafcbf1` (NU1010 for the three consuming test projects; bisect/rollback hazard) — deferred, history already on `main`
- [x] [Review][Defer] Login-format regex `^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$` admits trailing/consecutive hyphens GitHub forbids [`1-20-owner-approved-parity-closure-proof-packet.md` allowlist predicate] — deferred, pre-existing packet behavior masked today by exact-membership equality
- [x] [Review][Defer] Redundant `PackageVersion Update="Microsoft.Playwright"` duplicates the identical central 1.61.0 and will silently freeze the version on the next central bump [`Directory.Packages.props:32`] — deferred, pre-existing line not introduced by this range

_Code review 2026-07-18, loop 3, of range `a9718a21..working tree` (layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor). All seven restated Verification commands replayed and exit 0 (including the live `gh api` identity check); all three loop-2 resolutions verified genuinely present in the working tree; both packet predicates replayed green with an appended-login probe correctly rejected. 5 findings dismissed as noise. The items below are what remains._

- [x] [Review][Decision] The three loop-2 resolution edits are uncommitted while HEAD `3796e27e` (released 3.70.2) still records the pre-resolution spec (3 unchecked findings, superseded Verification commands) — the packet validator hardening, the TimeProvider override removal, and this spec's restated Verification exist only in the working tree, alongside 6 unrelated changed paths (`epic-3-context.md`, `sprint-status.yaml`, `architecture.md`, `epics.md`, `prd.md`, untracked `sprint-change-proposal-2026-07-18.md`) that the concurrent auto-commit loop may bundle into one commit, repeating the exact isolation breach loop 2 ratified — staging/committing is "Ask First", so the owner must choose how to land them. **Resolved 2026-07-18: owner approved a dedicated scoped commit; the concurrent loop's mixed staged bundle (which had absorbed mid-edit snapshots of these files) was unstaged first, and only the 1.20 resolution set was staged and committed, leaving the loop's planning-doc worktree changes untouched.**
- [x] [Review][Decision] Unratified `references/Hexalith.Memories` forward bump riding the working tree — checkout sits at `272c33bc` (feature commit) while HEAD and `ea6ce49b` pin `ce66d4ca`; no spec, ledger, or ratification narrative mentions it, and it will silently ride the next auto-commit. **Resolved 2026-07-18: owner chose reset; the staged gitlink was unstaged and the submodule checkout restored to pinned `ce66d4ca` (verified).**
- [x] [Review][Decision] Both operative packet allowlist validators accept multi-root JSON — they run plain `jq -e` (no `-s 'length == 1'` slurp guard like spec Verification command 2), so a file whose last document alone is valid exits 0 through the fail-closed gate (probed). Fixing the packet is "Ask First" gate logic; the same decision should settle whether a CI-lane Contracts.Tests allowlist fact is wanted (it would add a fifth copy of the membership literal). **Resolved 2026-07-18: owner approved hardening; both operative validators now slurp with `-s 'length == 1 and (.[0] | …)'` (probed: multi-root rejected, real allowlist passes). The optional CI allowlist fact was declined to avoid a fifth membership-literal copy.**
- [x] [Review][Patch] No automated check that `CLAUDE.md`, `AGENTS.md`, and `.github/copilot-instructions.md` remain identical normalized text — the rewrite introduces the sync contract while removing AGENTS/CLAUDE from the only positive content assertion; add a Contracts.Tests three-way equality fact [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/`] **Fixed 2026-07-18: `SharedInstructionEntryPointTests` asserts three-way normalized equality plus baseline-section presence (Contracts.Tests 711/711 green).**
- [x] [Review][Patch] Copilot baseline-path assertion weakened from resolved-link proof to base-less substring presence, so the historical wrong-base (`.github/references/…`) regression can return; strengthen the negative assertions and correct the misleading "submodule-relative fallback path" message [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/CommitMessagePolicyTests.cs:22`] **Fixed 2026-07-18: negative assertions now ban every `](references/`-anchored relative link form; message corrected to workspace-relative.**
- [x] [Review][Patch] Nothing observes the Builds-owns-versions invariant this range restores — re-adding a masking `PackageVersion Update` passes every test; add a guardrail asserting root `Directory.Packages.props` overrides no Builds-central ID, with an explicit allowlisted exception for the ledgered Playwright line [`Directory.Packages.props:31`] **Fixed 2026-07-18: `Root_package_props_does_not_override_builds_central_versions` added; it immediately caught live divergences `System.CommandLine` 2.0.9 < central 2.0.10 and `ModelContextProtocol` 1.4.0 < central 1.4.1 plus the no-op `NBomber` 6.5.0 pin — all three overrides removed, consumer projects (Admin.Cli, Admin.Mcp, LoadTests) restore/build-verified on the central versions; Playwright remains the sole ledgered exception.**
- [x] [Review][Patch] The deferred-work ledger's recommended replacement login regex `^[A-Za-z0-9](?:-?[A-Za-z0-9]){0,38}$` silently drops the 39-character cap (probed: accepts 77-character logins); correct the recorded recipe, e.g. `^(?=[A-Za-z0-9-]{1,39}$)[A-Za-z0-9](?:-?[A-Za-z0-9])*$` [`_bmad-output/implementation-artifacts/deferred-work.md`] **Fixed 2026-07-18: ledger recipe corrected (jq-probed: keeps the 39-character cap, rejects trailing/consecutive hyphens).**
- [x] [Review][Patch] Restated Verification command 4 passes vacuously (`test "" = ""`) when both command substitutions fail identically, and command 6 pins abbreviated `ba203bde` contradicting the section's immutable-reference preamble; add a non-empty guard and the full 40-hex SHA, logged in the Spec Change Log [`spec-1-20-add-github-approval-login.md` Verification] **Fixed 2026-07-18: command 4 wrapped with a non-empty guard, command 6 pinned to the full 40-hex SHA; all seven commands replayed exit 0.**
- [x] [Review][Defer] Shared instruction-baseline text regressions: the Agent Skills canonical-path (symlink) clause and the standalone-clone submodule-initialization rule were dropped in the rewrite, leaving a fresh standalone clone with no permitted path to the mandatory baseline — deferred, the baseline is shared normalized text owned upstream (Hexalith.AI.Tools); not unilaterally fixable in this repository
- [x] [Review][Defer] `DomainModuleAuthoringGuardrailTests.cs:21,208` cites a CLAUDE.md "Domain-Module Authoring" section that does not exist — deferred, pre-existing (already absent at baseline `a9718a21`); the rule itself is enforced on code and unaffected
- [x] [Review][Defer] Exact-membership literal now lives in four synchronized places with the retained generic predicates reduced to dead code, and the evidence-commit-A validator still lacks the login-format regex — deferred, consolidation note for the next approved gate-logic change

_Code review 2026-07-18, loop 4 (bmad-code-review), of committed range `a9718a21..4fc14c00` — the full spec-baseline range at the owner's choice, which includes the landed loop-3 resolution `f7b2aa1c` and three post-landing commits from other stories (layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor). Confirmed clean: all seven restated Verification commands replayed exit 0 (including the live `gh api` identity check); `f7b2aa1c` is scoped to exactly the seven ratified files with no planning-doc bundling; no commit after `f7b2aa1c` touches any 1.20 gate file (allowlist, packet, spec); both hardened packet validators re-probed green with multi-root and appended-login probes correctly rejected; sprint status still holds 1.20 `in-progress` with no availability or migration authorization. The live findings below concern the post-landing commits inside the range and hardening gaps in the guardrail tests this story added. 8 findings dismissed as noise or already-dispositioned._

- [x] [Review][Decision] Shared entry-point sync guardrail is red at HEAD — post-landing commit `01830544` added `- Validate the commit message with commitlint.` to `.github/copilot-instructions.md` only, so `SharedEntryPointsCarryIdenticalNormalizedText` (added by this story's `f7b2aa1c`) fails on `main` (independently replayed by three review layers; Contracts.Tests CI lane red). The fix direction is a policy call: (a) remove the bullet from the Copilot entry point (the baseline itself says repository-specific instructions belong in repository documentation, not the universal entry points — restores sync with the upstream-owned text), (b) propagate the bullet to `AGENTS.md` and `CLAUDE.md` (unilateral three-way divergence from the upstream Hexalith.AI.Tools baseline), or (c) route the addition upstream and revert locally meanwhile. **Resolved 2026-07-18 (loop 4): owner chose removal — the bullet deleted from the Copilot entry point, restoring the upstream-owned synchronized text; commit-message validation remains governed by the shared git instructions and repository commitlint tooling; three-way equality test replayed green.**
- [x] [Review][Decision] Unratified `references/Hexalith.Memories` forward bump recurred — `4fc14c00` (a Story 3.5 documentation commit) silently moved the gitlink from the loop-3-ratified pin `ce66d4ca` to `6d7fd8aa` with no ratification narrative in its message, the ledger, or any planning artifact; this repeats the exact pattern loop 3 reset hours earlier, and the same drift is live again right now (`references/Hexalith.FrontComposer` moving in the working tree under the concurrent loop). Options: ratify `6d7fd8aa` retroactively with a recorded narrative, or reset via a dedicated commit re-pinning `ce66d4ca`. **Resolved 2026-07-18 (loop 4): owner ratified `6d7fd8aa` retroactively; the fast-forward bump stands as committed, with the ratification narrative recorded in the Spec Change Log. No submodule reset performed.**
- [x] [Review][Decision] Catalog-refresh authority (Story 3.11, explicitly including .NET/ASP.NET security patch bands) is transitively chained behind this owner-gated story — 3.11 stays `backlog` until Story 3.5 is `done`, and 3.5's completion gate cannot close AC4 while Story 1.20 has not authorized Story 2.12's exact runtime/package identity. The documented escape valve is "approved change control revises the conflicting boundary"; whether to add a security-patch carve-out now or accept the chain until 1.20 closes is an owner scheduling/policy call. **Resolved 2026-07-18 (loop 4): owner accepted the chain as designed; the approved-change-control escape valve remains the recourse if a security patch becomes urgent before Story 1.20 closes. No carve-out authored.**
- [x] [Review][Decision] The packet's hardened validator predicates have no automated observer — reverting the `-s 'length == 1 …'` slurp guard or the exact-membership object inside the proof packet (or appending a valid-format login to the allowlist) leaves every CI lane green; discovery would wait for the next manual gate replay. The owner declined a CI allowlist-content fact in loop 3 to avoid a fifth membership-literal copy; a predicate-integrity test (asserting the packet's two jq blocks retain the slurp guard and exact-equality *shape*, without restating the membership) is a distinct choice and remains Ask-First gate-logic territory. **Resolved 2026-07-18 (loop 4): owner approved the predicate-shape observer — `ProofPacketValidatorIntegrityTests` asserts both slurped validators retain the slurp guard, schema/repository pins, exact key-set assertion, `.roles ==` object-equality shape, and non-empty/uniqueness residual predicates, without restating the membership literal (no fifth copy). The packet itself is untouched.**
- [x] [Review][Patch] The Builds-central masking guard scans only root-props `PackageVersion` items — a csproj `VersionOverride` (CPM's documented precedence mechanism) re-pins a central package with every test green (demonstrated: `VersionOverride="2.0.9"` on Admin.Cli's `System.CommandLine`); extend the guard to scan `src/`, `tests/`, and `perf/` project files for `VersionOverride` attributes [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContractsPackageDependencyTests.cs:60`] **Fixed 2026-07-18: `Project_files_do_not_version_override_central_package_versions` fails on any `VersionOverride` attribute across `src`/`tests`/`perf`/`samples`/`tools` project files (fail-closed: bans the mechanism outright, not just central IDs).**
- [x] [Review][Patch] `allowedOverrides` exempts `Microsoft.Playwright` at any version, not just the ledgered identical-to-central no-op — a future divergent local pin silently freezes the version, the exact masking class this story fixed for TimeProvider; assert allowlisted IDs' local version equals the Builds-central version so the next central bump fails loud [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContractsPackageDependencyTests.cs:52`] **Fixed 2026-07-18: allowlisted override IDs must now equal the Builds-central version exactly; the next central Playwright bump fails this test loudly instead of freezing silently, forcing the ledgered reconciliation.**
- [x] [Review][Patch] `centralPackageIds` has no non-empty assertion — a benign Builds catalog restructure (sub-imports, xmlns, renamed attributes) would silently disable the masking guard via a vacuous empty-set pass [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContractsPackageDependencyTests.cs:54`] **Fixed 2026-07-18: `ShouldNotBeEmpty` guard added; an empty central set now fails loudly.**
- [x] [Review][Patch] `LoadSharedPackageVersions` resolves only import fallback 1 (`Hexalith1BuildPackageProps`) — in umbrella layouts where fallback 2/3 is the effective catalog the guard throws file-not-found instead of validating the catalog actually in effect; mirror the four-branch `Exists()` import chain [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContractsPackageDependencyTests.cs:151`] **Fixed 2026-07-18: the helper now walks `Hexalith1BuildPackageProps`–`Hexalith4BuildPackageProps` and loads the first existing path, mirroring the props import conditions, with an explicit failure message when none exists.**
- [x] [Review][Patch] The anchored-link ban covers only three `](` prefixes — reference-style definitions (`]: references/`) and root-absolute links (`](/references/`) evade it, so the historical wrong-base regression can return through an unbanned markdown form; extend `anchoredLinkForms` [`tests/Hexalith.EventStore.Contracts.Tests/Packaging/CommitMessagePolicyTests.cs:36`] **Fixed 2026-07-18: `anchoredLinkForms` extended with `](/references/`, `]: references/`, `]: ./references/`, and `]: ../references/`.**
- [x] [Review][Defer] Commit `01830544` is misdescribed and mixed — its subject claims commitlint policy while 377 of its 378 lines are an unrelated Story 3.5 artifact, the third mixed-bundle recurrence this spec has recorded — deferred, history already on `main`; the operative consequences are the two Decision items above
- [x] [Review][Defer] Story 3.5 dependency-mode truth table has no row for configurations other than Debug/Release (e.g. `Staging`), leaving the reference-graph edge unspecified there [`_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-shared-package-catalog-and-source-package-reference-modes-plan.md`] — deferred, Story 3.5 spec content owned by that story's active cycle
- [x] [Review][Defer] Precedence between conflicting explicit `UseNuGetDeps` and `UseHexalithProjectReferences` values is undefined in Story 3.5's contract [`_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-shared-package-catalog-and-source-package-reference-modes-plan.md`] — deferred, Story 3.5 spec content owned by that story's active cycle
- [x] [Review][Defer] The seven ratified submodule source bumps are compile-verified only — no CI lane runs unit-test suites in source mode (`UseHexalithProjectReferences=true`); only the filtered `tenants-source-mode` launch-settings job exercises bumped source — deferred, CI-lane design belonging to Story 3.5's dual-mode validation scope

- [x] [Review][Decision] The loop-4 shape observer can retain every asserted token while becoming fail-open through an unreachable branch or appended `or true`, and it does not bind matches to the two operative executable commands. **Resolved 2026-07-18 during Story 3.1 code review: Administrator chose behavioral verification. `ProofPacketValidatorIntegrityTests` now extracts the two validators from executable Bash blocks, binds them to the candidate and evidence-A allowlist inputs, executes the real allowlist as a positive case, and rejects empty, wrong-schema, wrong-repository, extra-role, extra-member, and multi-document inputs. No fifth approved-membership literal was introduced and the proof packet remains untouched.**

_Code review 2026-07-21, loop 5 (bmad-code-review), of the story commit range `a9718a21..ea6ce49b` (layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor). Re-verified at HEAD: AC1 (exact four-role `["jpiquot"]` membership) holds; AC2's two hardened packet validators and `ProofPacketValidatorIntegrityTests` are present; the loop-2 `Directory.Packages.props` masking is fixed (the `Microsoft.Extensions.TimeProvider.Testing` override line is absent and `Root_package_props_does_not_override_builds_central_versions` is present). All four layers re-raised only findings already recorded and dispositioned across loops 1–4. One residual decision remains; the deferred build-isolation hazard is re-affirmed (already tracked); the remainder were dismissed as already-fixed, owner-ratified, or by-design._

- [ ] [Review][Decision] Frozen AC3 still contradicts the ratified/committed record and the operative Verification — the frozen acceptance criterion "no Story 1.20 packet field, sprint status, or submodule state has been altered by this task" (line 51) is literally false against story commit `ea6ce49b`, which bundled seven `references/` submodule bumps plus this spec file (and the out-of-story `ba203bde` `Directory.Packages.props` change), while the loop-3 restated Verification command (line 115) now *pins those seven submodule bumps as the ratified change-set*. The frozen AC and the passing verification therefore assert opposite things. Loops 2–4 resolved this by ratifying downstream and restating the mutable Verification while deliberately leaving the frozen block untouched. Options: (a) accept the standing ratification as-is (the frozen block stays contradicted-but-documented); (b) reconcile the frozen AC3 text through the `<frozen-after-approval>` "human renegotiates" path so the acceptance criterion matches the ratified reality. (sources: acceptance-auditor + blind-hunter + verification-gap)
- [x] [Review][Defer] Commit `ba203bde` (`Directory.Packages.props` `Include`→`Update`) is unbuildable in isolation — NU1010 for the three consuming test projects until `ea6ce49b` bumps Builds to `cfafcbf1`; bisect/rollback hazard on committed history — deferred, re-affirmed (already recorded loop 2 and in `deferred-work.md`; history on `main`, builds clean at HEAD). (sources: edge-case-hunter + blind-hunter)

## Spec Change Log

- 2026-07-17, review loop 1: Review found that the documented generic allowlist predicate accepted additional valid-format logins and that the scoped diff command did not verify the isolation acceptance criterion. Verification now requires the exact four-role object with `jpiquot` as the sole member of every array and explicitly checks the packet, story, sprint tracker, and root submodule paths for changes. This avoids silently accepting over-authorization or unrelated mutations. KEEP: preserve the approved `jpiquot` assignment to all four roles, the existing schema/repository identities, and every fail-closed packet predicate.
- 2026-07-17, review loop 2: Review found that the identity command could succeed for a different authenticated login or GitHub host, the JSON command could accept a stream containing more than one root value, and worktree-to-index isolation could miss staged, committed, untracked, or omitted-submodule changes. Verification now pins `github.com`, requires the result to equal `jpiquot`, requires exactly one JSON root, compares every tracked path and submodule against the recorded baseline, and checks the complete untracked-file set. This avoids validating the wrong identity, malformed multi-document input, or hidden unrelated mutations. KEEP: retain loop 1's exact four-role membership assertion and preserve the approved allowlist-only behavior.
- 2026-07-18, post-commit code review (bmad-code-review): The committed range broke the loop-2 isolation contract — commit `ea6ce49b` absorbed seven fast-forward root-submodule bumps and this spec file alongside the allowlist edit (concurrent auto-commit loop), and `ba203bde` (`Directory.Packages.props`) postdated the recorded baseline — so the worktree-scoped commands 3–5 could never pass at HEAD. Owner ratified the committed state and approved restating Verification against the immutable story commit: commands are now root-pinned, exit-code-asserted, prove the roles changed exactly from empty to `["jpiquot"]` with non-role fields unchanged, and pin the exact ratified change-sets of `ea6ce49b` and `ba203bde`. Owner additionally approved hardening both operative proof-packet allowlist validators (candidate gate and evidence-commit-A re-check) to exact four-role membership, closing the loop-1 gap where the exact-membership predicate lived only in this spec; the unrelated local `Microsoft.Extensions.TimeProvider.Testing` 10.7.0 override absorbed into the range was removed in favor of the Builds-central 10.8.0. KEEP: exact single-login membership `["jpiquot"]` in all four roles, every fail-closed packet predicate, and the frozen intent block untouched.
- 2026-07-18, review loop 3 (bmad-code-review): All seven restated Verification commands replayed green and the loop-2 resolutions were verified present, but they were uncommitted while the concurrent loop staged a mixed bundle including mid-edit snapshots of the gate files. Owner approved: landing the resolution set as one dedicated scoped commit; resetting the unratified `references/Hexalith.Memories` checkout to pinned `ce66d4ca`; and hardening both operative packet allowlist validators with a single-document slurp guard (`-s 'length == 1 and (.[0] | …)'`), closing a probed multi-root pass-through. Verification command 4 gained a non-empty guard against a vacuous empty-equals-empty pass and command 6 now uses the full 40-hex SHA. New Contracts.Tests guardrails land in the same commit: three-way entry-point normalized-equality, an anchored-relative-link ban in the Copilot entry point, and a Builds-central version-masking test that immediately caught and removed live `System.CommandLine`/`ModelContextProtocol` divergences and the no-op `NBomber` pin (Playwright remains the sole ledgered exception). KEEP: exact single-login membership `["jpiquot"]` in all four roles, every fail-closed packet predicate, and the frozen intent block untouched.
- 2026-07-18, review loop 4 (bmad-code-review, committed range `a9718a21..4fc14c00`): The landed resolution commit `f7b2aa1c` verified exactly scoped and no later commit touched any 1.20 gate file, but two post-landing commits from other stories broke surfaces this story pinned. Owner decided: the commitlint bullet that `01830544` added to `.github/copilot-instructions.md` alone (turning the three-way sync test red on `main`) is removed rather than propagated — repository-specific instructions stay out of the universal entry points and the upstream-owned synchronized text is restored; the `references/Hexalith.Memories` fast-forward bump `ce66d4ca` → `6d7fd8aa` that `4fc14c00` absorbed without narrative is ratified retroactively as committed (this entry is the durable ratification record); the Story 3.11→3.5→1.20 security-refresh chaining is accepted as designed with approved change control as the escape valve; and a packet predicate-shape observer is approved — `ProofPacketValidatorIntegrityTests` asserts both operative allowlist validators keep the slurp guard, identity pins, exact key-set, `.roles ==` equality shape, and residual predicates without restating the membership literal, so silent weakening of the hardened gate now fails CI while the packet itself stays untouched. Guardrail hardening from the same review: project-file `VersionOverride` ban, allowlisted-override central-version equality (Playwright freeze now fails loud), non-empty central-set guard, four-branch Builds import-chain mirroring, and reference-style/root-absolute link forms added to the anchored-link ban. Contracts.Tests 713/713 green. KEEP: exact single-login membership `["jpiquot"]` in all four roles, every fail-closed packet predicate, and the frozen intent block untouched.

- 2026-07-18, Story 3.1 code review: Administrator superseded the loop-4 shape-only observer with behavioral verification. The focused Contracts test now executes both operative packet validators against the current allowlist and adversarial mutations, binds them to their intended executable blocks/inputs, and retains membership single-sourcing; the frozen intent and proof packet are unchanged.

## Verification

_Restated 2026-07-18 with owner approval after the change was committed as `ea6ce49b8656ef7ee7267ac3cc4949734a31821d` (see Spec Change Log). Commands are root-pinned, exit-code-asserted, and reference immutable commits, so they pass from any working tree that contains the story commit._

**Commands:**
- `test "$(gh api --hostname github.com user --jq .login)" = jpiquot` -- expected: exits zero only for the approved authenticated GitHub login.
- `jq -e -s 'length == 1 and (.[0] | .schema == "hexalith.eventstore.github-approval-role-allowlist/v1" and .repository == "Hexalith/Hexalith.EventStore" and .roles == {"eventstore_owner":["jpiquot"],"release_owner":["jpiquot"],"architecture_owner":["jpiquot"],"story_1_16_reviewer":["jpiquot"]} and all(.roles[]; type == "array" and length > 0 and length == (unique | length) and all(.[]; type == "string" and test("^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$"))))' "$(git rev-parse --show-toplevel)/_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json"` -- expected: exits zero (working-tree allowlist holds the exact approved membership).
- `test "$(git -C "$(git rev-parse --show-toplevel)" show ea6ce49b8656ef7ee7267ac3cc4949734a31821d:_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json | jq -cS .roles)" = '{"architecture_owner":["jpiquot"],"eventstore_owner":["jpiquot"],"release_owner":["jpiquot"],"story_1_16_reviewer":["jpiquot"]}'` -- expected: exits zero, proving the story commit records exactly the approved four-role membership.
- `parent_shape="$(git -C "$(git rev-parse --show-toplevel)" show ea6ce49b8656ef7ee7267ac3cc4949734a31821d^:_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json | jq -cS '[del(.roles), all(.roles[]; length == 0)]')" && test -n "$parent_shape" && test "$parent_shape" = "$(git -C "$(git rev-parse --show-toplevel)" show ea6ce49b8656ef7ee7267ac3cc4949734a31821d:_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json | jq -cS '[del(.roles), true]')"` -- expected: exits zero, proving the parent's role arrays were all empty and no non-role field changed; the non-empty guard prevents a vacuous `"" = ""` pass when both extractions fail identically.
- `test "$(git -C "$(git rev-parse --show-toplevel)" -c diff.ignoreSubmodules=none diff-tree --no-commit-id --name-only -r ea6ce49b8656ef7ee7267ac3cc4949734a31821d | sort | paste -sd ' ' -)" = "_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-20-add-github-approval-login.md references/Hexalith.AI.Tools references/Hexalith.Builds references/Hexalith.Commons references/Hexalith.FrontComposer references/Hexalith.Memories references/Hexalith.PolymorphicSerializations references/Hexalith.Tenants"` -- expected: exits zero, pinning the story commit's tracked change-set to exactly the ratified nine paths (allowlist, this spec, and seven fast-forward root-submodule bumps absorbed by the concurrent auto-commit loop).
- `test "$(git -C "$(git rev-parse --show-toplevel)" -c diff.ignoreSubmodules=none diff-tree --no-commit-id --name-only -r ba203bdea0e8e42ff58f24f55ad8d64c3d3b84de | paste -sd ' ' -)" = Directory.Packages.props` -- expected: exits zero, pinning the only other commit inside the recorded baseline range to exactly the out-of-story `Directory.Packages.props` change (ratified as Builds version-alignment work).
- `git -C "$(git rev-parse --show-toplevel)" cat-file -e ea6ce49b8656ef7ee7267ac3cc4949734a31821d:_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-20-add-github-approval-login.md` -- expected: exits zero, confirming this spec is tracked as of the story commit (supersedes the pre-commit untracked-file check).

## Suggested Review Order

**Approved intent**

- Human-owned scope fixes one authenticated login across all four existing roles.
  [`spec-1-20-add-github-approval-login.md:16`](../../../archive-v6/implementation/spec-1-20-add-github-approval-login.md#L16)

**Authorization mapping**

- Existing fail-closed roles gain `jpiquot` without changing schema or repository identity.
  [`1-20-github-approval-role-allowlist.json:5`](../../../../implementation-artifacts/1-20-github-approval-role-allowlist.json#L5)

**Verification**

- Exact identity, single-document membership, and whole-tree isolation checks prevent drift.
  [`spec-1-20-add-github-approval-login.md:61`](../../../archive-v6/implementation/spec-1-20-add-github-approval-login.md#L61)

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R12 — FR36 in the approved v6 planning sources.
- R17 — NFR12 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
