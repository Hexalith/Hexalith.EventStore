---
title: 'Story 5.8: Runtime Topology Drift Tests'
type: feature
ticket: 8
created: '2026-12-14'
status: in-review
baseline_revision: '131e078c656b88a717fdda39d31f2eb1360b1993'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran:
  - quick
review_loop_iteration: 2
context:
  - docs/architecture/candidates/eventstore-admin-activity.yaml
  - docs/architecture/candidates/eventstore-postgresql-state-stores.yaml
  - docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml
  - docs/architecture/candidates/README.md
  - docs/architecture/dapr-infrastructure-inventory.yaml
  - module/hexalith.module-manifest.v2.json
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R9, R14, R15

**Problem:** Story 5.6 AppHost parity, Story 5.16/5.17 candidate contracts, `deploy/dapr/` provider templates, read-only Platform declarations, and live `daprd` sidecars are validated separately with no unified canonical topology projection, bounded-exception drift comparator, independent adversarial drift suite, live allowed/denied end-state harness, or sanitized runtime evidence emitter.

**Approach:** Add a typed canonical topology projection, deterministic drift comparator, independent adversarial fixtures, live local `daprd` runtime/workload harness, and sanitized SHA-256 evidence emitter in `Hexalith.EventStore.AppHost.Tests`, reporting unexecuted production/provider lanes explicitly as `Unproven` until Story 5.7 delivers the bound profile.

## Boundaries & Constraints

**Always:**
- R6: Compare exact typed mappings across workload/resource names, app IDs, receiving sidecars, callers, component paths/types/versions, references/scopes, physical targets, value-free principal refs, reader bindings, conflict-guard mode and qualified SDK/runtime/component versions, guarded-init/restore posture, key-prefix, topics, subscriptions, routes, dead-letter topics, ACL operations, resiliency targets, health paths, and placement/scheduler args.
- R6 / R9: Model environment-specific and pre-5.7 legacy/Platform deltas solely as explicit bounded exceptions (owner, rationale, source, resource, field, expected, observed); reject ignored fields or production-grant widening.
- R6 / R9 / R15: Report every drift failure with exact `(source, resource, field, expected, observed)` and prove independent failure across missing, extra, duplicate, conflicting, placeholder, default-open, unbound, and case-mismatched identities using independent fixtures (no comments, substring matching, or implementation-copied data).
- R14: Prove live local `daprd` args, runtime version, app IDs, `/v1.0/metadata` components/types/versions, subscriptions, `/alive` health, resiliency load, and allowed vs denied workloads (state, invocation/ACL, publish/subscribe/callback/dead-letter, health, absent-credential) via persisted state-store end-state, broker/callback observations, and sidecar denial evidence.
- R15: Verify identical provider-neutral invariants across `deploy/dapr/*` variants (`state.postgresql`/`state.azure.cosmosdb`; `pubsub.kafka`/`pubsub.rabbitmq`/`pubsub.azure.servicebus.topics`) with explicit provider-owned metadata only; mark unexecuted production/provider lanes `Unproven`; scrub paths, tokens, credentials, connection strings, raw payloads, and tenant inventories before hashing/emitting evidence.

**Never:**
- Never modify frozen contracts (`docs/architecture/candidates/*`, `module/hexalith.module-manifest.v2.json`, `docs/architecture/dapr-infrastructure-inventory.yaml`), `deploy/dapr/*`, `src/*`, `references/*`, or existing 5.6/5.16/5.17/legacy tests.
- Never start Story 5.7 (Path C1 SQL/roles, production template rewrites, bound-profile acceptance) or Story 5.9 (operator docs).
- Never commit `_bmad-output/**/evidence/` or `docs/evidence/`, emit unexpected skips, weaken checks, or claim observed-runtime production closure without Story 5.7.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R6 | Cross-source parity | Live AppHost run/publish model + 5.16/5.17 candidates + manifest + inventory | Exact typed field parity; local/pre-5.7 deltas matched strictly to bounded exceptions | Fail with `(source, resource, field, expected, observed)` |
| R6 / R9 | Adversarial drift | Independent fixtures mutating missing, extra, duplicate, conflicting, placeholder, default-open, unbound, case-mismatch, and grant-widening exception | Every high-risk mapping class and failure mode fails independently | Structured mismatch naming source, resource, field, expected, observed |
| R15 | Provider variants & `Unproven` | `deploy/dapr/*` state (`postgresql`, `cosmosdb`) and pubsub (`kafka`, `rabbitmq`, `servicebus`) templates | Provider-neutral invariants identical; only declared provider-owned metadata varies; production/provider runtime lanes report `Unproven` | Fail if invariant diverges or unexecuted lane reports `Verified`/skips |
| R6 / R9 | Platform descriptor | Read-only `references/Hexalith.Platform/.../Declarations/eventstore.json` | Parsed without starting a second AppHost; shared bindings match and pre-5.7 deltas stay bounded | Report `Unproven` if absent; fail on unapproved drift |
| R14 | Live `daprd` metadata & negative drift | Real `daprd` + Redis `6379` on valid staged dirs + mutated missing-YAML / unexpected-component / wrong-config runs | Valid sidecars match canonical projection (`appId`, `1.19.3`, components, subscriptions, `/alive`, resiliency); mutated runs fail drift even when `daprd` starts | Fail with mismatched sidecar, field, expected, observed |
| R9 / R14 | Allowed vs denied live workloads | Live `daprd` + local HTTP receiver (`defaultAction: deny` ACL, channel-token & tenant guards) + Redis DB 0–3 readback | Allowed state, invocation, publish/subscribe/callback, and `/alive` persist expected state; wrong-app/verb/path/tenant/topic, isolated-sidecar, poison-callback, and absent-credential calls perform zero protected downstream writes/deliveries | Assert sidecar/ACL error + zero receiver/state/broker end-state |
| R15 | Sanitized evidence | Captured evidence with workspace paths, bearer token, connection string, raw payload, tenant IDs | Binds git SHA, model ID, YAML SHA-256 digests, `daprd` version, mappings, observations, `Unproven` limits, UTC timestamp; sensitive data scrubbed before `contentSha256` | Throw if any secret, path, payload, or tenant leaks |
| R14 / R15 | Missing local runtime | `daprd` or Redis `127.0.0.1:6379` unavailable | Explicit `Unproven` failure naming missing prerequisite | Never pass or skip into closure |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.AppHost/{Program,DaprResourceDirectory,DaprComponentPathResolver}.cs` & `DaprComponents/*.yaml` -- Read-only AppHost inputs.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/{AppHostSidecarArgumentParityTests,AppHostDaprMetadataLiveProbeTests}.cs` -- Reference patterns (`BeforeStartEvent`, `CommandLineArgsCallbackAnnotation`, `EvaluateEnvironmentAsync`, `daprd` resolution); leave untouched.
- `docs/architecture/candidates/*.yaml`, `module/hexalith.module-manifest.v2.json`, `docs/architecture/dapr-infrastructure-inventory.yaml`, `deploy/dapr/*.yaml`, `references/Hexalith.Platform/src/Hexalith.Platform.Composition/Declarations/eventstore.json` -- Read-only inputs resolved via `RepositoryProjectPaths.GetRepositoryRoot()`.
- `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (new, one C# type per file):
  - Model: `TopologyProjection`, `WorkloadTopologyEntry`, `ComponentTopologyEntry`, `AclRuleTopologyEntry`, `SubscriptionTopologyEntry`, `ResiliencyTargetTopologyEntry`, `ConflictGuardPosture`, `BoundedTopologyException`, `TopologyDriftFinding`, `ProviderLaneStatus`, `LaneVerificationState`.
  - Projectors/Loader: `StrictTopologyYamlLoader`, `AppHostTopologyProjector`, `CandidateContractTopologyProjector`, `DeployTemplateVariantProjector`, `PlatformDescriptorTopologyProjector`.
  - Comparator/Evidence: `ApprovedTopologyExceptionCatalog`, `TopologyDriftComparer`, `TopologyDriftEvidenceDocument`, `TopologyEvidenceSanitizer`, `TopologyDriftEvidenceEmitter`.
  - Live harness/Tests: `TopologyProbeHttpEndpoint`, `LiveSidecarObservation`, `LiveDaprTopologyHarness`, `DeterministicTopologyDriftTests`, `AdversarialTopologyDriftTests`, `ProviderVariantParityTests`, `RuntimeTopologyLiveDriftTests`, `TopologyDriftEvidenceSanitizationTests`.

## Tasks & Acceptance

**Execution:**
- [x] In `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/`, address the December 19 patch list and follow-up triage. In the comparator and parsers pin subscription details, route grants, channel exclusions, descriptor fields, staged inputs and emitted arguments. Pin the expected overlay independently and bound the whole discrepancy set. Test each rejected mutation.
- [x] In the same directory verify receiving policy content, mounted scope denials, token and sidecar error identities, distinct delivery effects, scoped cleanup and post-action log evidence. Retain sanitized per-probe observations and digests, including state and broker outcomes. Distinguish parsing from parity. Repeat all verification commands.
- [x] In `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/`, project the synthetic 5.18 overlay on 5.16/5.17 separately from the original projection. Compare it with independent exact expectations. Exercise both literal GETs, distinct authorities, channel, deadlines, default deny, zero retries and blocked handoff. Reject legacy state, defaults, inherited DB access, new grants, callbacks/subscriptions and orphaned policy targets. Track AppHost Compatibility explicitly, including the run-only endpoint without recording endpoint values. Keep discrepancies with publish, provider templates and Platform visible and non-waivable. No final hosted render is available.
- [x] In the same directory, correct the specific projection, comparison, live probe and evidence omissions in the 5.18 replay triage below with focused regression tests. Keep all existing tests. Use only fixture-owned Redis data. Verify lawful owner writes, scoped reads, domain-event/Direct and independent dead-letter behavior and no protected effects on denials to the extent supported locally. Keep unobserved behavior Unproven.
- [x] Rerun the topology namespace, full AppHost suite and the four Server classes against the revised source. Keep hosted comparison in review pending the approved 5.7 handoff. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (model records + `StrictTopologyYamlLoader.cs`) -- Define immutable typed projection records for all Story 5.8 fields, duplicate-key-rejecting YAML loader, `LaneVerificationState`, `BoundedTopologyException`, and `TopologyDriftFinding` -- Establishes exact typed comparison surface (one type per file).
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (4 projector classes) -- Project canonical topologies from live AppHost model/CLI args/env/YAMLs, closed 5.16/5.17 candidates + manifest/inventory, `deploy/dapr/*` provider variants, and read-only Platform descriptor -- Produces comparable normalized inputs without altering frozen sources.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (`ApprovedTopologyExceptionCatalog.cs`, `TopologyDriftComparer.cs`, `DeterministicTopologyDriftTests.cs`, `ProviderVariantParityTests.cs`) -- Implement exact typed drift comparison, bounded exception validation (rejecting grant widening), provider-variant parity, Platform read-only comparison, and `Unproven` lane reporting -- Enforces deterministic parity and Story 5.7 boundary.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AdversarialTopologyDriftTests.cs` -- Author independent negative fixtures across every high-risk mapping class and all 8 drift modes plus grant-widening exception rejection -- Proves independent failure with exact `(source, resource, field, expected, observed)`.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (`TopologyProbeHttpEndpoint.cs`, `LiveSidecarObservation.cs`, `LiveDaprTopologyHarness.cs`, `RuntimeTopologyLiveDriftTests.cs`) -- Run live `daprd` sidecars verifying CLI args, version `1.19.3`, `/v1.0/metadata`, subscriptions, `/alive`, resiliency, mutated-topology failures, and allowed/denied state, ACL invocation, pub/sub/callback/DLQ, health, and credential end-states -- Proves runtime enforcement beyond HTTP status codes.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (`TopologyDriftEvidenceDocument.cs`, `TopologyEvidenceSanitizer.cs`, `TopologyDriftEvidenceEmitter.cs`, `TopologyDriftEvidenceSanitizationTests.cs`) -- Emit deterministic sanitized SHA-256 runtime evidence (opt-in disk output via `HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR`) and test secret/path/payload/tenant scrubbing -- Guarantees verifiable, support-safe retained evidence.

**Acceptance Criteria:**
- R6 / R9: WHEN deterministic drift tests compare AppHost, 5.16/5.17 candidates, manifest/inventory, `deploy/dapr/*`, and read-only Platform descriptor, all mappings shall match or bind to an explicit non-widening bounded exception with zero unexpected skips.
- R6 / R9 / R15: WHEN adversarial fixtures mutate any high-risk mapping class across all 8 drift modes or a grant-widening exception, each case shall fail independently with exact `(source, resource, field, expected, observed)`.
- R14: WHEN the live local `daprd` lane runs, sidecar args, runtime version, loaded components, subscriptions, `/alive`, resiliency, negative mutated topologies, and allowed/denied state, ACL, broker/callback, and credential end-states shall match the canonical projection.
- R15: WHEN provider variants and evidence sanitization run, provider-neutral invariants shall hold across all `deploy/dapr/*` variants, unexecuted production/provider lanes shall report `Unproven`, and no secret, path, payload, or tenant ID shall survive pre-hash sanitization.

## Implementation Notes

- Added 33 single-type C# files strictly under `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/`; zero edits to frozen contracts, `deploy/dapr/*`, `src/*`, `references/*`, or existing tests.
- External commits `5cce30835` and `ac807c2c9` landed on `test/tenant-bootstrap-api` after `baseline_revision` (`131e078c656b88a717fdda39d31f2eb1360b1993`); Story 5.8 changes are strictly the untracked files in `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` and this plan.
- Hosted production PostgreSQL Path C1 / Kafka / OpenBao runtime (`production-postgresql-kafka-v1`), Sentry mTLS SPIFFE caller-allow (`mtls-sentry-spiffe-acl`), hosted Platform composition runtime (`platform-hosted-runtime`), and deferred provider runtimes (`deferred-cosmosdb`, `deferred-rabbitmq`, `deferred-servicebus`) remain explicitly reported `Unproven` pending Story 5.7, Story 3.21 Phase B, and AD-26.
- All 11 verified Pass 1 (`quick`) findings and all 7 verified Pass 2 (`quick`) findings were patched and re-verified; no findings were deferred. Rebased onto fresh branch `feat/runtime-topology-drift-tests` from `origin/main` (`01ccfd101`) and re-verified (`0 Warning(s)`, `0 Error(s)`, `120/120` `TopologyDrift` tests passing).

## Review Status

The 5.18 replay and December 19 corrections are ready for review. The separate InvocationOnly model admits only the two scoped Admin GETs and preserves the 5.16/5.17 inputs. Local run and publish retain Compatibility. Only run binds the owner endpoint. The replay reports differences from the legacy sources without applying exceptions.

The [original topology suite](https://github.com/Hexalith/Hexalith.EventStore/pull/452) is on main. The new comparison is local. The Platform descriptor declares only the gateway. The provider templates still give Admin state access. The final Platform render and hosted readbacks depend on 5.7. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

The hosted production runtime lane `production-postgresql-kafka-v1` remains **Unproven** pending Story 5.7's exact-profile handoff. The handoff must bind the PostgreSQL Path C1, Kafka, and OpenBao profile to the resolved Platform topology, rendered configuration digests, and same-attempt sidecar and workload observations.

On fresh `origin/main` at `4185df4de65c048508501268cdf72fc3368fc698`, the AppHost Release build reported zero warnings and errors, and all 120 topology drift tests passed with zero skips using local `daprd` 1.19.3 and Redis.

## Plan Change Log

The 5.18 handoff exposed a gap in the original comparison plan. Preserve the baseline projections, negative cases and local Dapr results. Add a separate review projection and the missing independent comparisons below. Do not reinterpret local Compatibility or an earlier synthetic Platform descriptor as hosted proof. The original implementation is already on main. Apply corrections in place and preserve unrelated work.

The December 19 quick review found that the replay could accept extra grants and report unmeasured results. Correct the existing merged suite in place. KEEP all existing independent cases, fixture isolation, explicit Unproven limitations and separate baseline and overlay. Preserve concurrent 5.7 work.

## Review Triage Log

### December 19 verification review (quick)

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Sample ACL | high | defer | Carried from the non-Admin waiver review. DEP-014 and DEP-033 match the extra sample workload and route by key, so a change of receiver default remains invisible. |
| Descriptor bindings | high | patch | The new reference checks only cover paths. Non-secret store and caller mappings and the workload audience, claims and principal flag are present in the manifest but omitted from validation. |
| Inventory coverage | high | defer | The merged version reader predates the Admin replay. It reads four bound versions and leaves the actor state matrix, including reader and owner declarations, outside semantic comparison. |
| Owner address | high | patch | The new presence check accepts a different host or port despite the explicit owner sidecar port in the model. |
| Identity waiver | high | patch | A same-route namespace or trust change has no added rule finding. A production exception can therefore hide an authority change. |
| ACL provenance | medium | patch | RecordDenial accepts HTTP 403 by itself. Only the initial probe confirms the policy message. |
| Stale observation | medium | patch | Metadata is read before waiting for the health callback. The returned subscription snapshot can predate readiness. |
| Direct claim | medium | patch | A default options instance exercises the validator but cannot establish configured transport for the running model. |
| Workload principals | high | patch | The template copies the provider principal into workload references, so an opaque authType evades component and finding redaction. |

### December 19 replay follow-up (quick)

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Subscription waiver | high | bad_plan | DEP-053 matches a route key alone. The extra subscription exits before scope, payload, name and dead-letter checks. The parser drops conditional rules. |
| Admin wildcard | high | patch | The synthetic rule suppresses the addition when a field differs, letting a publish field waiver hide the grant. |
| Rendered arguments | high | bad_plan | Run rendering overwrites duplicate app IDs and falls back to model config on ambiguous or missing flags. |
| Staged inputs | medium | bad_plan | AppHost hashes the source directory separately from parsed files and reconstructs keys from names. Verify selected files against configured paths. |
| Descriptor | high | bad_plan | Activation, roles, paths, profile, callers and unsubscribed producer topics bypass the current gateway projection. |
| Channel-only GETs | high | patch | Base validation runs before the two GETs are appended. Neither is checked against the channel-only paths. |
| Replay oracle | high | bad_plan | Copying the review and checking selected differences allows changed inherited health or additional grants. |
| Empty endpoint | medium | patch | ContainsKey accepts a blank configuration value. |
| Live receiving policy | high | bad_plan | Launch validation reuses the supplied path and runtime mapping retains only its basename. |
| State denials | high | bad_plan | Missing mounts and arbitrary unsuccessful reads cannot establish enforcement of scopes or token requirements. |
| Poison and subscription logs | high | patch | The initial snapshot can race log callbacks and its denial can satisfy the unrelated poison predicate. |
| Wrong tenant | high | patch | The marker is identical across requests and equality to one misses repeated rejections. |
| Tenant topics | high | bad_plan | The sample counter topic appears in both evidence inputs and is absent from both tenant lists. Unknown tenant prefixes also survive. |
| Provider findings | high | patch | The emitter replaces metadata in components alone. Both finding lists contain original values. |
| Lane claims | medium | bad_plan | Parsing marks template and descriptor comparisons verified even when the ACL writer supplies no comparisons. |
| Persisted evidence | medium | bad_plan | Neither writer runs in the state or broker probes, omitting persisted outcomes and the bound broker digest. |

The following two tables record findings before correction. All 22 were addressed in the local replay. No findings were deferred. Hosted qualification remains separate.

### Quick review after the first replay

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Binding loss | high | patch | The projection retains bindings only for recognized receivers. A case-mismatched unscoped consumer can disappear. |
| Resiliency loss | high | patch | The gateway path key is hardcoded and the input parser discards targets without a direction. The initial orphan test only mutated a projected record. |
| Platform Admin visibility | high | patch | The gateway selector ignores extra servers and the path selector drops both legacy Admin settings. |
| Local exceptions | medium | patch | Extra ACL rules compare by route key alone. The local wildcard exceptions would still match after a change of trust domain or action. |
| Unauthorized subscription | medium | patch | The test publishes to a topic the subscriber never requested. Check an actual denied subscription before asserting no callbacks. |
| Caller and method | high | patch | The probe checks caller names and methods independently and supplies different simulated names from the caller processes. Verify the declared pairs and keep authenticated SPIFFE identity unproven. |
| Credential copies | high | patch | Provider metadata redaction leaves copies of inline credential values in principal and comparison fields. Refuse literal values before projection. |
| Denial provenance | medium | patch | The original evidence retained only the permissive sidecar. Capture the strict receiver observations and policy digests where the denials occur. |

### Quick review for the 5.18 handoff

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Admin overlay | high | bad_plan | CandidateContractTopologyProjector reads only the two base declarations. The separate AdminActivityReviewTests checks the delta in isolation. |
| Profile and owner endpoint | high | bad_plan | AppHostTopologyProjector omits both environment keys that HexalithEventStoreExtensions sets for local compatibility. |
| Empty caller policies | high | bad_plan | DaprYamlTopologyParser and CandidateContractTopologyProjector discard a caller default when its operations are absent or empty. Reject default-open callers even then. |
| Delivery classes | high | bad_plan | CandidateContractTopologyProjector discards declared topic lists after checking duplicates and concatenates live and producer dead-letter entries. Validate each class separately. |
| Canonical duplicates | medium | bad_plan | The candidate binding dictionary overwrites a repeated app key. TopologyDriftComparer validates duplicates only for observed data before collapsing expected entries. |
| Topic exceptions | high | bad_plan | TopologyDriftComparer compares allowedTopics and protectedTopics but does not prevent exceptions widening those grants. |
| Descriptor ownership | medium | bad_plan | PlatformDescriptorTopologyProjector drops runtime binding servers, invocation receiver and secret configuration keys present in the module manifest. |
| Live arguments | medium | bad_plan | LiveDaprTopologyHarness omits port, placement, scheduler and mounts, retaining only a configuration basename. Compare actual arguments with independent launch inputs. |
| Metadata loss | medium | bad_plan | LiveDaprSidecarHandle overwrites components, breaks after the first callback route and assumes raw payload mode is false. Reject ambiguous observations. |
| Tenant callback | high | bad_plan | TopologyProbeHttpEndpoint matches a substring anywhere in the envelope. The topic itself contains the authorized tenant. Test a wrong tenant on that same topic. |
| Stream cleanup | high | bad_plan | RedisDirectProbeClient deletes all stream entries since a snapshot or the whole initially empty key. Isolate fixture traffic and preserve foreign messages and consumer groups. |
| Opt-in evidence | medium | bad_plan | RuntimeTopologyLiveDriftTests seals the document but does not call TryWriteOptInEvidence. |
| Evidence provenance | medium | bad_plan | TopologyDriftEvidenceEmitter omits normalized mappings and substitutes a zero hash if Git fails. The live caller supplies only the AppHost projection, losing candidate and provider limitations. |
| Tenant disclosure | high | bad_plan | The live subscription uses alpha.counter.events. TopologyEvidenceSanitizer does not recognize alpha and the caller supplies no tenant list. Redact before hashing and test the emitted result. |

### Pass 1 (`quick`) — 2026-12-14

Verdict counts: `high: 3`, `medium: 6`, `low: 2`, `false: 1`, `maybe-false: 0`.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | Diff lines 1–124 show edits to `dapr-infrastructure-inventory.yaml`, `DaprInternalAuthenticationHandlerTests.cs`, etc. | `false` | reject | Refuted by `git status --short` and `git log -n 3`: commits `5cce30835` and `ac807c2c9` were external commits on `test/tenant-bootstrap-api` after `baseline_revision`; Story 5.8 modified zero tracked files. |
| 2 | `AppHostTopologyProjector.cs` (191–194, 224–229, 271–274, 375–382, 498–539) & `DeployTemplateVariantProjector.cs` (166–229): tautological inventory version read, tracked `resiliency.yaml` read instead of mounted `--resources-path`, hardcoded `eventstore` principals, masked CLI `--dapr-http-port` drift, hardcoded `deploy/dapr/` health/port/path keys | `high` | `patch` | Verified directly in both files: `AppHostTopologyProjector` reads `bound_versions` from `dapr-infrastructure-inventory.yaml`, ignores mounted `--resources-path` for `resiliency.yaml`, masks `--dapr-http-port != 3501`, and fabricates 4 principals regardless of `env`; `DeployTemplateVariantProjector` hardcodes health/port/path keys not present in `deploy/dapr/*.yaml`. Fix by sourcing versions from `Directory.Packages.props`/`AppHost.csproj`/runtime lock, reading mounted `resiliency.yaml`, preserving observed CLI `--dapr-http-port`, deriving principals from `env`, and leaving unmodeled `deploy/dapr/` fields null/empty with explicit bounded exceptions. |
| 3 | `TopologyDriftComparer.cs` (74–85, 184–241, 629–643): production grant-widening validation bypasses and dead `scopes == "<absent>"` check | `high` | `patch` | Verified: `IsStructuralProductionGrantWidening` only blocks `scopes` widening on `statestore` (missing `operational-statestore`/`tenants-statestore`/`pubsub`), misses `publishingScopes`/`subscriptionScopes`, ACL `action` `deny->allow`, `actorStateStore` `False->True`, extra `workload`/`component`, production prefixes (`apphost-publish`, `k8s-*`), and `ex.Source` wildcard check. Fix all checks and add adversarial coverage. |
| 4 | `CandidateContractTopologyProjector.cs` (205–238, 338–343, 483–527), `DaprYamlTopologyParser.cs` (380–426), `TopologyDriftComparer.cs` (468–507): ignored 5.17 delivery/channelOnly fields, silent non-mapping op skip, missing resiliency retry policy & circuit-breaker params, uncompared `SourceFileName` | `medium` | `patch` | Verified: candidate projector omits `delivery.*` / `invocation.channelOnly` validation and skips non-mapping op nodes; resiliency entry omits retry `policy` and circuit-breaker params (`maxRequests`/`interval`/`timeout`/`trip`); `CompareComponents` ignores `SourceFileName`. Parse/compare all fields and update exact bounded local-dev exceptions. |
| 5 | `DeterministicTopologyDriftTests.cs` (89–122): publish mode not compared via `TopologyDriftComparer.Compare` | `medium` | `patch` | Verified: publish-mode test runs ad-hoc `ShouldBe` checks without `TopologyDriftComparer.Compare` against candidate contract. Add full `TopologyDriftComparer.Compare(candidate, publish, approvedPublishExceptions, rejectPlaceholders: true)` with zero stale exceptions. |
| 6 | `RuntimeTopologyLiveDriftTests.cs` (553–834) & `TopologyProbeHttpEndpoint.cs` (82, 107–120, 279–302): Phase A blanket lockout without selective allow-vs-deny note, Phase B missing caller-app-ID check, wrong counter on `forbidden-operation`, `ResetObservations()` omits `_receivedBodies` | `medium` | `patch` | Verified: `forbidden-operation` increments `_rejectedForbiddenTenantCount`, `ResetObservations()` leaves `_receivedBodies` populated, Phase B never enforces caller app-ID, and Phase A demonstrates fail-closed self-hosted non-mTLS lockout (while Sentry mTLS SPIFFE selective allow-vs-deny remains explicitly `Unproven`). Fix counter/reset, add caller-app-ID guard and wrong-caller negative in Phase B, and record `mtls-sentry-spiffe-acl` explicitly as `Unproven` in runtime evidence. |
| 7 | `RuntimeTopologyLiveDriftTests.cs` (62–388): missing `/alive` health probing on `eventstore-admin` and `tenants`; live negative baselines hand-coded instead of derived from `AppHostTopologyProjector`; `TopologyDriftEvidenceEmitter` never fed real live observations | `medium` | `patch` | Verified in lines 128–160 and 212–342. Wire `/alive` `TopologyProbeHttpEndpoint` on `eventstore-admin` and `tenants`, derive expected live projections from `AppHostTopologyProjector.ProjectRunModeAsync`, and feed real `LiveSidecarObservation`s into `TopologyDriftEvidenceEmitter.BuildAndSanitize` verifying sealed SHA-256 output. |
| 8 | `RuntimeTopologyLiveDriftTests.cs` (992–1022, 1062–1066): `opsMonitorSidecar` subscription readiness race and leftover Redis DB 0 stream entries | `medium` | `patch` | Verified: line 1007 publishes immediately after `StartSidecarAsync` before confirming `opsMonitorSidecar.ObserveAsync(opsMonitorApp)` / `LoadedSubscriptions`, and `finally` leaves entries in `AllowedTopic` and `OpsMonitorDlqTopic`. Wait for `ObserveAsync` + `LoadedSubscriptions` before publishing and trim/clean up test stream entries in `finally`. |
| 9 | `TopologyEvidenceSanitizer.cs` (130–190, 279–286) & `TopologyDriftEvidenceEmitter.cs` (79–86, 124–146): JSON-escaping leak-check bypass, nested-JSON `RawPayloadMarkerRegex` truncation, incomplete POSIX path regex, first-wins `LaneStatuses` dedup | `high` | `patch` | Verified in both files: `JsonSerializer` escapes `"`, `+`, `\`, bypassing `Contains(rawSensitive)`; `\{[^}]*\}` stops at first `}` on nested JSON; POSIX regex misses `/mnt/`, `/workspaces/`, `/private/`, `/srv/`; `BuildAndSanitize` first-wins dedup can mask `Unproven` with `Verified`. Fix all four and add regression tests in `TopologyDriftEvidenceSanitizationTests`. |
| 10 | `DeployTemplateVariantProjector.cs` (375–393): asymmetric provider-owned metadata validation (only validates `candidate`, never `baseline`) | `medium` | `patch` | Verified: lines 375–393 never check `baseline.ProviderOwnedMetadata` against `DeclaredProviderOwnedMetadataKeys`. Validate both `baseline` and `candidate` and add a negative test case. |
| 11 | `AdversarialTopologyDriftTests.cs` (320–351): Mode 5 placeholder test does not exercise identical placeholders on both sides | `low` | `patch` | Verified: `expected` stays resolved while only `mutated` gets placeholders. Add dual-side identical-placeholder test assertion proving drift still fails when both sides carry placeholders. |
| 12 | `RuntimeTopologyLiveDriftTests.cs` (undisposed `HttpResponseMessage` instances) & stray blank lines in `DeterministicTopologyDriftTests.cs:13` and `ProviderVariantParityTests.cs:12` | `low` | `patch` | Verified: >20 `HttpResponseMessage` instances lack `using` and both files have a blank line after `{`. Dispose all `HttpResponseMessage`s with `using` and remove the two blank lines. |

### Pass 2 (`quick`) — 2026-12-14

Verdict counts: `high: 4`, `medium: 3`, `low: 0`, `false: 0`, `maybe-false: 0`.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | `TopologyDriftComparer.cs:187-313`: `IsStructuralProductionGrantWidening` bypasses for empty/omitted `scopes`, removal of restricted apps in `publishingScopes`/`subscriptionScopes`, and 6-prefix production source allowlist | `high` | `patch` | Verified: `HasAddedSetMember` allowed empty/`<absent>` `scopes` (unrestricted in Dapr), `HasWidenedDaprScopeMap` only checked `expTopics.Count == 0`, and non-listed prod sources (`prod-eu`, `aks-prod`) bypassed checks. Switched to fail-closed non-production source set, flagged empty/`<absent>` `scopes` and any dropped app in scope maps, and added adversarial tests. |
| 2 | `DaprYamlTopologyParser.cs:19-26,88-128,218` & `TopologyDriftComparer.cs:569-609`: silent drops of `allowedTopics`/`protectedTopics`, uncompared `ProviderOwnedMetadata`, and empty `httpVerb` list on ACL operations | `high` | `patch` | Verified: `allowedTopics`/`protectedTopics` were excluded from `ProviderOwnedMetadata` without being parsed, `CompareComponents` skipped `ProviderOwnedMetadata`, and missing `httpVerb` emitted zero rules. Parsed/compared `AllowedTopics`, `ProtectedTopics`, and `ProviderOwnedMetadata` across both comparators, threw on empty `httpVerb`, bound exact Redis/deploy metadata exceptions, and added negative tests. |
| 3 | `AppHostTopologyProjector.cs`, `CandidateContractTopologyProjector.cs`, `DeployTemplateVariantProjector.cs`, `LiveDaprTopologyHarness.cs`: hardcoded posture/SDK versions/deploy refs, only `mountedResiliencyPaths[0]` parsed, fabricated `ResiliencyConfigPath`, uninspected `delivery.topics` / duplicate grants | `high` | `patch` | Verified across all four projectors. Derived honest `ConflictGuardMode`/`GuardedInitRestorePosture` per source, validated parity across every mounted `resiliency.yaml`, required `resiliency.yaml` for `EventStore:ResiliencyConfigPath`, derived deploy workload component/principal refs from component `Scopes`, validated `delivery.topics` elements and duplicate grants, parsed optional `enableDeadLetter`, and marked unmodeled live sidecar SDK versions explicitly. |
| 4 | `TopologyEvidenceSanitizer.cs:254-284,404,410,413-417`: quoted/JSON secret assignments, libpq space-delimited PostgreSQL connection strings, `/tmp` prefix scrub leaking host path suffixes, and escaped/array payloads missed | `high` | `patch` | Verified: `/tmp` prefix replacement ran before `PosixHostPathRegex` leaking `secret-run/accesscontrol.yaml`, `SecretAssignmentRegex` skipped quoted/JSON values, `ConnectionStringRegex` required semicolons, and `PayloadObjectStartRegex` skipped escaped `\"payload\":` and `[...]` arrays. Fixed scrubbing order, regexes (handling `\u003Credacted-`), balanced `{}`/`[]`/escaped container scrubbing, and added regression tests. |
| 5 | `RuntimeTopologyLiveDriftTests.cs:1056-1077` & `TopologyProbeHttpEndpoint.cs:275-280`: poison-callback DLQ check races `daprd` response processing and omits sidecar `publishingScopes` denial log assertion | `medium` | `patch` | Verified: `_poisonDroppedCount` incremented before writing `{"status":"DROP"}` and test asserted Redis stream length without waiting for `daprd` denial logs. Moved counter increment after response write and waited for + asserted `subscriberSidecar.GetLogsSnapshot()` denial evidence for `DeadLetterTopic` before checking Redis stream length. |
| 6 | `TopologyDriftComparer.cs:364-469,779-798`: missing unbound `app` resiliency check, non-`pubsub.*` subscription component check, missing placeholder fields, and embedded `<placeholder>` detection | `medium` | `patch` | Verified in `ValidateObservedStructuralInvariants` and `CheckPlaceholder`. Added unbound `app` resiliency target check, `pubsub.*` type check on subscriptions, placeholder checks on workload principals/bindings, subscriptions, ACL caller/path, and component metadata/topics, and regex detection for embedded `<...>` placeholders with adversarial tests. |
| 7 | `PlatformDescriptorTopologyProjector.cs:122-138`: conflicting `recoveryClass` values across `runtime.dapr` entries silently overwrite instead of throwing | `medium` | `patch` | Verified: loop overwrote `stateRecovery`/`eventsRecovery`. Enforced single consistent `recoveryClass` per capability and unique `configurationKey`, throwing `InvalidDataException` on conflict, with a dedicated unit test. |

## Design Notes

- **Single type per file:** Enforce `hexalith-llm-instructions.md` strictly (one type per `.cs`, file-scoped namespaces, Allman braces, `_camelCase` fields, XML docs on public/protected/internal members, `using` outside namespace, CRLF).
- **Consolidate AppHost rendering cleanly:** Implement `AppHostTopologyProjector` independently in `TopologyDrift/` using `DistributedApplicationTestingBuilder` + `BeforeStartEvent` + `CommandLineArgsCallbackAnnotation` without modifying `AppHostSidecarArgumentParityTests` (zero churn to Story 5.6).
- **Self-hosted ACL proof:** Launch live `daprd` receivers with isolated `NAMESPACE`, `trustDomain: public`, and a temporary `defaultAction: deny` `Configuration` YAML matching 5.17 exact tuples plus channel-token/tenant guards in `TopologyProbeHttpEndpoint`, proving zero downstream writes/deliveries on sidecar or app-layer denial.
- **No committed evidence:** Build, sanitize, validate, and hash evidence in memory during tests; write JSON to disk only when `HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR` points outside tracked repo paths.

## Verification

### December 19 follow-up review patches (14 items)

All 14 `[Review][Patch]` items from the second 2026-12-19 review (5 High, 8 Medium, 1 Low) were resolved across `TopologyDrift` with targeted regression tests and re-verified against local `daprd` 1.19.3 and Redis `127.0.0.1:6379`:

- `dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Release -m:1` — exit 0 (`0 Warning(s)`, `0 Error(s)`).
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll -namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift` — exit 0 (`263` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `8.555s`).
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll` — exit 0 (`752` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `86.783s`).
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -m:1 && dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.DaprComponentValidationTests -class Hexalith.EventStore.Server.Tests.DaprComponents.ProductionDaprComponentValidationTests` — exit 0 (`0 Warning(s)`, `0 Error(s)`; `182` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `0.306s`).
- `git diff --check && bash scripts/check-committed-files.sh` — exit 0 (`check-committed-files: tracked files pass (10194 checked)`).

Final production closure on Story 5.8 remains gated on Story 5.7 (hosted production profile `production-postgresql-kafka-v1` and `admin-activity-hosted` remain **Unproven**; Phase B remains `BLOCKED_NOT_FOR_EXECUTION`).

### December 19 local corrections

The topology suite addresses all 20 original patches and all seven patches from the verification review. The seven previous deferrals remain open, including the sample ACL waiver. The actor state inventory comparison is a further deferral. The commands under Invocation-only Admin replay ran in a disposable copy based on `0ab83bead5b86e43d244833d93853f88331ee94d` with the uncommitted workspace changes. All 38 topology C# files matched the workspace. Both Release builds had 0 warnings and 0 errors. The topology namespace passed 251 tests including 66 additional cases. The full AppHost suite passed 740 tests including those 251. The four Server classes passed 182 tests. All reported 0 errors, failures, skipped or unrun tests. The whitespace and tracked-file checks passed (10,190 files).

The matrix ran through DeterministicTopologyDriftTests, AdminActivityReplayTests, AdversarialTopologyDriftTests, ReplayRegressionTests, ProviderVariantParityTests, RuntimeTopologyLiveDriftTests (including both missing prerequisites) and TopologyDriftEvidenceSanitizationTests. The local Dapr 1.19.3 and Redis runs used `HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR` outside the checkout. The four documents covered metadata, state, invocation and broker delivery. Their hashes recomputed independently. The 41 outcomes included one owner write per database, zero denied invocation writes, zero unauthorized callbacks, zero poison forwards and one producer dead-letter callback. The isolated broker denial returned HTTP 404 with `ERR_PUBSUB_NOT_FOUND`. The test now distinguishes it from the publisher scope denial (HTTP 403).

These results cover the local replay only. The exact hosted render, replacement and sidecar readbacks remain Unproven pending 5.7. No CI or maintainer approval is claimed.

### Invocation-only Admin replay

On 2026-12-18 the revised source based on `4eea72479d8f2a6dc01e16691d20e817ced8960b` passed the commands below in a fresh `run-with-temp` clone. Both Release builds had zero warnings and errors. The full AppHost suite passed 674 tests, including all 185 topology tests. The four Server classes passed 182 tests. Neither suite had failures or skips. All 38 topology source files matched the verified copy by SHA-256. The tracked-file and whitespace checks passed.

The local Dapr 1.19.3 and Redis probes verified scoped state reads and writes, denied invocations, a refused subscription, wrong-tenant delivery rejection and independent dead-letter handling. The opt-in evidence included both strict receiver observations, generated policy digests and five denials. Tests checked redaction and hashes before writing to disposable storage.

The local check covered the Direct default and validator. The December 19 replay also checks gateway transport overrides emitted by AppHost. Actor and SignalR delivery, authenticated SPIFFE caller grants, hosted Admin activity and provider runtimes remain **Unproven**. Repeat the comparison against the approved Platform render, cold boot, replacement and runtime observations when 5.7 supplies them. The original review remains open.

**Commands:**
- `dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Release -m:1` -- expected: 0 warnings, 0 errors.
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll -namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift` -- expected: all Story 5.8 deterministic, adversarial, provider-variant, live `daprd`, and sanitization tests pass (0 failed, 0 skipped).
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll` -- expected: full `AppHost.Tests` regression passes (0 failed, 0 skipped).
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -m:1 && dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.DaprComponentValidationTests -class Hexalith.EventStore.Server.Tests.DaprComponents.ProductionDaprComponentValidationTests` -- expected: 5.16, 5.17, and legacy Dapr tests pass (0 failed, 0 skipped).
- `git diff --check && bash scripts/check-committed-files.sh` -- expected: exit 0, zero edits to frozen contracts, `deploy/dapr/*`, `src/*`, or `references/*`.

**Observed post-review verification (`ac807c2c9`, 2026-12-14, Pass 2 patched, local `daprd 1.19.3` + Redis `127.0.0.1:6379`):**
- `dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Release -m:1` — exit 0 (`0 Warning(s)`, `0 Error(s)`, `2.77s`).
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll -namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift` — exit 0 (`120` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `6.244s`).
- `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll` — exit 0 (`609` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `85.712s`).
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -m:1 && dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.DaprComponentValidationTests -class Hexalith.EventStore.Server.Tests.DaprComponents.ProductionDaprComponentValidationTests` — exit 0 (`0 Warning(s)`, `0 Error(s)`; `182` passed, `0` errors, `0` failed, `0` skipped, `0` not run, `0.320s`).
- `git diff --check && bash scripts/check-committed-files.sh` — exit 0 (`check-committed-files: tracked files pass (10108 checked)`). Local deterministic and self-hosted `daprd 1.19.3` evidence only; final observed-runtime production closure remains gated on Story 5.7 and hosted CI + maintainer PR approval.

## Code Review

### 2026-12-19

**Original code review complete.** 0 `decision-needed`, 20 `patch`, 7 `defer`, 3 rejected.

Reviewed the 24 files in `a75b97a23` covering the invocation-only Admin replay. All four reviewers reported. An isolated .NET probe reproduced eight comparison, parsing and evidence issues. This review did not rerun the live Dapr or hosted suites. Story 5.7 still owns hosted parity.

- [x] [Review][Patch] A publish waiver can hide an added Admin wildcard [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftComparer.cs:725]
  In the isolated comparison the added GET wildcard passed with one trust-domain waiver and zero outstanding findings.
- [x] [Review][Patch] Comparison findings preserve opaque provider values [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftEvidenceEmitter.cs:96]
  An opaque fixture value survived in the sealed JSON. CompareDictionary copies the original values and the sanitizer treats them as ordinary strings.
- [x] [Review][Patch] New Admin GETs escape channel-only validation [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AdminActivityReviewProjector.cs:107]
  Adding the readiness GET to channelOnly.subscriptionCallbacks still yielded an identical review. The contradictory grant survives the overlay.
- [x] [Review][Patch] Descriptor discards activation flags and Admin profile [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/PlatformDescriptorTopologyProjector.cs:116]
  Setting enabled to false still compared equal in the isolated probe. Neither the activation flags nor non-path Admin profile feed the projection.
- [x] [Review][Patch] Live comparison accepts a different receiving policy with the same filename [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/LiveDaprTopologyHarness.cs:259]
  The path added at 262 is also the expectation at 276, then reduced to its basename at 390. A different same-name config has no independent check.
- [x] [Review][Patch] A previous subscription denial can satisfy the poison check [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1139]
  The denial at 1141 guarantees the second half of the 1189 predicate before forwarding. A generic broker error can pass.
- [x] [Review][Patch] Any unsuccessful state read counts as an access denial [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:583]
  The read assertion at 593 accepts a server error, whereas the missing-token write at 510 specifically requires 401.
- [x] [Review][Patch] Absent mounts mask component scope enforcement [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:465]
  The mounted directories at 465–503 show that missing-file isolation is covered. Scope enforcement on an available file has no independent live check.
- [x] [Review][Patch] Failed negative cases leave Redis keys behind [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:635]
  The finally blocks at 635–638 and 1024–1025 omit denied keys and any extra invocation sequence numbers.
- [x] [Review][Patch] Overlay expectations copy the reviewed projection [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AdminActivityReplayTests.cs:62]
  A changed inherited Tenants health path is copied into both operands at 62. The test only checks selected fields beyond ACLs.
- [x] [Review][Patch] Retained mappings lose the receiving file identity [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftEvidenceEmitter.cs:126]
  The emitter nulls the receiving filename, and cleaned launch paths no longer identify which file each sidecar selected. This weakens traceability.
- [x] [Review][Patch] Retained evidence omits state and broker outcomes [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:230]
  The two writer calls cannot include the other test methods’ end states or the rewritten broker configuration. The three pairs do include all provider types.
- [x] [Review][Patch] An empty owner endpoint counts as configured [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AppHostTopologyProjector.cs:382]
  ContainsKey accepts whitespace, while HasConfiguredEnvValue at 613–616 distinguishes it. Run mode can report an unusable endpoint as bound.
- [x] [Review][Patch] Subscription denial log capture can race readiness [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1139]
  Async process callbacks append logs independently of the metadata request. The single snapshot creates a timing-dependent failure.
- [x] [Review][Patch] A repeated rejection can miss the polling condition [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1210]
  The counter only increments. Two deliveries before polling leave the predicate false for the rest of the timeout.
- [x] [Review][Patch] Wrong-tenant writes can be invisible in Redis [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1086]
  Rewriting the same key with the same data would leave the marker unchanged. The accepted queue is independent of the write.
- [x] [Review][Patch] Admin policy comparison lacks field-by-field negative tests [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftComparer.cs:749]
  The equal-rule test and parser exceptions never exercise differing same-key policies. An omitted comparison could pass both.
- [x] [Review][Patch] A literal reference marker passes as a structured secret binding [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/DaprYamlTopologyParser.cs:57]
  There is no paired structural fixture. The isolated parser check returned identical principals for a marker-shaped scalar and a structured reference.
- [x] [Review][Patch] Replay assertions allow additional discrepancies [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AdminActivityReplayTests.cs:131]
  ShouldContain accepts extra drift alongside a known discrepancy. This can hide new differences from the test result, though opt-in reports contain some of them.
- [x] [Review][Patch] Negative fixtures introduce unrelated port drift [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:288]
  The extra port finding is deterministic but each negative already checks its intended mismatch. The incidental noise complicates diagnostics.

- [x] [Review][Defer] Non-Admin ACL waivers match by route key alone [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftComparer.cs:723] — deferred: The parent comparer already waived these non-Admin rules by key. The replay narrows that behavior only for Admin. Track typed checks for the remaining catalog entries.
- [x] [Review][Defer] Malformed binding collections are treated as empty [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/CandidateContractTopologyProjector.cs:147] — deferred: The parent parser at line 170 already treated non-sequence bindings as missing. Track strict list validation at the YAML input boundary.
- [x] [Review][Defer] Default state targets skip policy validation [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/CandidateContractTopologyProjector.cs:582] — deferred: The parent already skipped unknown fields on default state targets. Track a closed schema for these targets alongside the new directional checks.
- [x] [Review][Defer] Malformed metadata can appear empty [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/LiveDaprSidecarHandle.cs:132] — deferred: The parent metadata loops at 111 and 124 already treated non-arrays as empty. Track strict collection validation separately.
- [x] [Review][Defer] Empty deny callers vanish from comparisons [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/CandidateContractTopologyProjector.cs:413] — deferred: The parent candidate parser at 362 and the existing YAML parser emit operation records only. Track representation of empty caller identities in both inputs.
- [x] [Review][Defer] Live comparison shares normalization and substitutes unobserved values [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1351] — deferred: The parent live projector already used constant physical targets and null key prefixes. Track independent runtime readbacks and keep unmeasured values unproven.
- [x] [Review][Defer] Evidence has no command or test outcome fields [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftEvidenceDocument.cs:19] — deferred: The evidence record predates the replay and lacks runner output. Track linking test results and command provenance to the document at the runner boundary.

#### Rejected

- `false` — Effective retry and deadline interaction remains unresolved. The review declaration makes no claim to effective hosted retry policy. Hosted Admin is expressly Unproven at 139–140, pending the separate handoff.
- `false` — Hosted agreement is outside the replay. Hosted readbacks require the 5.7 handoff. This change explicitly keeps that lane Unproven and the ticket open.
- `false` — Local fixtures do not demonstrate hosted authority or production freshness. The local checks are intentionally limited to the fixture. The explicit hosted Admin, mTLS and Direct runtime limitations preclude interpreting them as production qualification.

### 2026-12-19

**Code review complete.** 0 `decision-needed`, 14 `patch`, 8 `defer`, 6 rejected.

All four reviewers examined the 21 files changed from `1885c4e84` through `4060028da`. An isolated .NET 11 probe exercised the projectors, comparator, subscription parser and rendered argument checks. The unchanged descriptor and sample passed. A changed role was rejected and a normal added dead-letter topic produced two findings. This review did not rerun the full AppHost or live sidecar suites. Hosted parity remains unproven pending Story 5.7.

- [x] [Review][Patch] Literal dead-letter topic matches missing value [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftComparer.cs:820]
  High impact. Compare the nullable values before formatting diagnostics. The probe accepted a literal `<null>` under the sample waiver and reported two findings for a normal destination.
- [x] [Review][Patch] Route syntax ignores the subscription version [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/DaprYamlTopologyParser.cs:387]
  High impact. Pin the route form to `apiVersion`. Replacing `routes.default` with `route` under `dapr.io/v2alpha1` produced zero findings.
- [x] [Review][Patch] Dynamic listener is checked only for valid range [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AppHostTopologyProjector.cs:683]
  High impact. Check each rendered port against its allocated endpoint. Two dynamic sidecars both passed with port 46111.
- [x] [Review][Patch] Additional indexed caller input is invisible [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/PlatformDescriptorTopologyProjector.cs:218]
  High impact. Check children of the caller binding as well as the parent. Adding `Authentication:DaprInternal:AllowedCallers:0` produced no difference even though the Aspire extension uses indexed keys.
- [x] [Review][Patch] Application arguments satisfy sidecar flag checks [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AppHostTopologyProjector.cs:669]
  High impact. Stop parsing sidecar flags at `--`. The validator accepted configuration and health flags supplied entirely after that separator.
- [x] [Review][Patch] Top-level review profile is never asserted [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/AdminActivityReplayTests.cs:40]
  Medium impact. Assert `ProfileId` against `InvocationOnly` in the replay. The comparison accepted a changed projection profile when the workload profile stayed intact.
- [x] [Review][Patch] Expected receiving policy loses the configured directory [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1547]
  Medium impact. Carry the selected relative path through to the digest lookup. The resolver accepts nested files, but the live expectation rebuilds a root-level key from the filename.
- [x] [Review][Patch] State probe omits two component inventories [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:529]
  Medium impact. Verify all five state sidecars. Lines 533–535 omit the owner and subscriber, so additional components on either can go undetected.
- [x] [Review][Patch] Later broker outcomes lack final checks [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1424]
  Medium impact. Assert the final stream deltas and the sealed JSON values. The last reads follow the zero-write checks, and swapping allowed and denied outcomes preserves the count and checksum checks.
- [x] [Review][Patch] Scope test does not require the denied files to be mounted [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:529]
  Medium impact. Compare Admin and Tenants mount digests with those captured by the authorized owners. Removing a denied file yields the same store-not-found error as a scope denial.
- [x] [Review][Patch] No comparison covers replacement resiliency bytes [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/LiveDaprTopologyHarness.cs:445]
  Medium impact. Compare the mounted resiliency digest with the independent AppHost digest. A same-name file with altered retries can pass both launch and readback checks.
- [x] [Review][Patch] Mixed secret declaration test repeats the marker condition [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/ReplayRegressionTests.cs:376]
  Medium impact. Use a valid environment reference alongside the structured secret in one case. Both current cases trigger the literal-marker guard even if the mixed-binding guard is removed.
- [x] [Review][Patch] Blank owner test calls the wrong validator [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/ReplayRegressionTests.cs:495]
  Medium impact. Pass empty and whitespace-only values to `ValidateOwnerEndpoint` in run mode. `HasConfiguredEnvValue` no longer validates this binding.
- [x] [Review][Patch] Sealing documentation names a nonexistent parameter [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftEvidenceEmitter.cs:160]
  Low impact. Remove the `probeOutcomes` tag from `SealSanitizedDocument`. The parameter belongs to `BuildAndSanitize`.

- [x] [Review][Defer] Gateway identity input references disappear [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/PlatformDescriptorTopologyProjector.cs:200] — deferred: The parent also dropped issuer and JWT references. The new input checks target store and Dapr caller bindings. Track issuer binding coverage separately.
- [x] [Review][Defer] Bulk delivery setting is discarded [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/DaprYamlTopologyParser.cs:399] — deferred: The earlier subscription model already omitted bulk delivery. Track that field alongside other delivery options.
- [x] [Review][Defer] The earlier suite still omits some identities [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/TopologyDriftComparer.cs:755] — deferred: Existing non-Admin ACL waivers are already in deferred work, along with the independent earlier issues in the plan.
- [x] [Review][Defer] Gateway interface policy is omitted [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/PlatformDescriptorTopologyProjector.cs:294] — deferred: The parent extracts only invocation tuples. Track the interface authorization contract separately.
- [x] [Review][Defer] Malformed descriptor subscription looks absent [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/PlatformDescriptorTopologyProjector.cs:342] — deferred: The object-only subscription guard is unchanged from the parent. Track descriptor shape validation independently.
- [x] [Review][Defer] Unauthorized delivery observation ends after a fixed delay [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1409] — deferred: The 600 ms delay and callback check predate the change. Track a broker progress control for this lane.
- [x] [Review][Defer] Standalone evidence is insufficient for closure [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1463] — deferred: The earlier runner provenance gap is already in deferred work and requires evidence from the runner.
- [x] [Review][Defer] Subscription metadata may precede consumer readiness [tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/RuntimeTopologyLiveDriftTests.cs:1331] — deferred: Medium, unverified. Trace Redis group creation versus Dapr metadata publication and the first publish on the pinned runtime to settle the ordering.

#### Rejected

- `false` — Input digest capture recognizes fewer forms than validation. The only real launcher at 259–269 always builds separate arguments and the staged resources in these probes are all .yaml. No alternate spelling reaches this collector.
- `false` — Live projection falls back to the current filesystem. The real launcher always captures the config digest at 279 and ObserveAsync rechecks before returning. The fallback runs on synthetic expectations. The fixture retains the same staged directories through projection.
- `false` — Orphaned principal strings can survive evidence redaction. The deploy projector at 165–167 derives references directly from the same components. The other projectors use named references or constants. No orphaned opaque input reaches emission here.
- `false` — Known drift remains visible in passing replay tests. The agreed replay explicitly requires known local gaps to remain unapproved and visible. The tests pin them and make no hosted acceptance claim.
- `false` — Local evidence does not establish hosted policy. The plan explicitly leaves hosted behavior unproven for the 5.7 handoff. No assertion treats local launch arguments as hosted qualification.
- `false` — Fixture probes cannot establish production effects. The receiver is intentionally a local fixture and the lane labels explicitly keep production effects unproven.
