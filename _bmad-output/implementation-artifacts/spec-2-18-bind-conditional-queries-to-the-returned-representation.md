---
title: 'Story 2.18: Bind Conditional Queries To The Returned Representation'
type: 'bugfix'
created: '2026-11-28'
status: 'in-review'
baseline_commit: '629d3325684d603887dfb2d916909a70b83e765a'
route: 'dispatch'
review_loop_iteration: 0
story_key: '2-18-bind-conditional-queries-to-the-returned-representation'
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-2-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** When a `ProjectionBacked` query omits an ETag, `QueriesController.Submit` calls `IETagService.GetCurrentETagAsync` post-read and attaches that tag to the response header and body. If the projection advances from revision 1 to revision 2 between the read and the lookup, revision 1 is labeled with revision 2's ETag and a follow-up conditional request can falsely return `304` (FR4-C3, NFR8, NFR12).

**Approach:** Remove the post-read `IETagService` lookup in `QueriesController.Submit` so ETags are emitted only from valid strong producer-bound validators on eligible `ProjectionBacked` reads. Also bind a deterministic representation-specific strong self-routing validator in `EventReplayProjectionActor.ExecuteQueryAsync` from the exact returned `ProjectionState.StateBytes`. Replace post-read lookup tests and verify deterministic revision-1/revision-2 interleaving and producer-bound `200`/`304` behavior through both `QueriesController` and `EventStoreGatewayClient`.

**Decisions (owner, 2026-11-28):**
- **Option B (`EventReplayProjectionActor`):** Bind a strong self-routing ETag in `EventReplayProjectionActor.ExecuteQueryAsync` using `SelfRoutingETag.Encode(projectionType, base64url(SHA256(StateBytes)[..16]))` (no `ProjectionState` schema or write-path change), keeping built-in replay projections, `Sample.BlazorUI`, smoke preflight, and Tier 3 E2E tests race-free while untagged producers continue returning `200` without an ETag.
- **Keep full spec:** Retain as a single cohesive spec.

## Boundaries & Constraints

**Always:**
- Emit `ETag` (header and `Metadata.ETag`) only when a `ProjectionBacked` response with non-whitespace `ProjectionType` supplies a valid strong producer validator.
- On missing or non-strong/malformed producer validators, return `200 OK` with no `ETag` header and `Metadata.ETag == null`, preserving payload and independent projection metadata (`Provenance`, `Lifecycle`, `ProjectionVersion`, `IsStale`, `IsDegraded`, `ServedAt`, `Paging`, `WarningCodes`).
- Evaluate `If-None-Match` only after auth and routing; return `304` only on a matching eligible producer-bound strong validator and `200` on changed representations or ineligible shapes (explicit paging/search/filters/orderBy/freshness, non-identity payload, lossy version/warnings, weak/wildcard/malformed/over-limit/mixed headers, `HandlerComputed` or `Unknown` routes).
- In `EventReplayProjectionActor.ExecuteQueryAsync`, derive the validator solely from the read `ProjectionState`'s valid `ProjectionType` and `StateBytes` (16-byte SHA-256 prefix -> 22-char base64url suffix); omit `ETag` if `ProjectionType` is invalid.
- Keep `QueriesController` constructor signatures (`IETagService` parameter unused) and `IETagService`/`DaprETagService`/`ETagActor`/`CachingProjectionActor` intact for NFR12 compatibility and Gate 2 actor caching.
- Use `python3 -B tools/validate-phase-4-story-completion.py` for completion; keep status open if refused for high-risk `NFR12`.

**Never:**
- Call `IETagService.GetCurrentETagAsync` from `QueriesController.Submit`.
- Change `ProjectionState` wire serialization or write paths to attach validators.
- Weaken `EventStoreGatewayClient`, `RestApiControllerEmitter`, or `QueryResponseProvenancePolicy` provenance/freshness checks.
- Omit `NFR12` coverage, write `status: done` directly, or commit `evidence/` folders.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Untagged rev-1 with rev-2 advance | `ProjectionBacked` rev-1 payload, `Metadata.ETag == null`; `IETagService` holds rev-2 tag | `200 OK`, rev-1 payload, no header/body ETag, independent metadata preserved; `IETagService` uncalled; follow-up `If-None-Match` with rev-2 tag returns `200` | N/A |
| Producer-bound strong ETag | Eligible `ProjectionBacked` read with `"v1"`, matching repeat, then changed `"v2"` | Initial `200` + `"v1"` (header + body); repeat `304` after auth/routing + provenance/metadata headers; changed payload `200` + `"v2"` | N/A |
| Invalid producer ETag | `ProjectionBacked` read with `W/"v1"`, `*`, `"quoted"`, `bad"q`, `a\r\nb`, leading/trailing space, or >4096 chars | `200 OK`, payload and independent metadata preserved, no header/body ETag; conditional request returns `200` | Fail closed (omit tag) |
| Ineligible route or shape | `HandlerComputed`/`Unknown`, blank `ProjectionType`, explicit policy inputs, non-identity payload, or lossy version/warnings | Non-`ProjectionBacked`/blank target omit ETag and return `200`; policy/payload/lossy-header cases return `200` (no `304`) | Freshness policy 400 `query_projection_stale` unchanged |
| `EventReplayProjectionActor` read | Persisted `ProjectionState` for rev-1, then updated `StateBytes` for rev-2 | Returns `Metadata.ETag` in `<base64url(projectionType)>.<22-char base64url>` bound to `StateBytes`; identical bytes yield same tag, changed bytes yield different tag; invalid `ProjectionType` omits ETag | N/A |
| Gateway client untagged read | Typed + untyped `EventStoreGatewayClient.SubmitQueryAsync` against Kestrel returning untagged rev-1 while rev-2 advances | `IsNotModified == false`, `ETag == null`, `Metadata.ETag == null`, payload and metadata preserved; conditional retry returns `200` | Existing 502 on invalid `304` unchanged |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/Controllers/QueriesController.cs:65,76-116,388-494,629-704` -- Remove post-read `eTagService.GetCurrentETagAsync` (L397-407); validate strong producer ETag; keep constructor signatures and existing conditional/provenance/freshness/lossless-header guards.
- `src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:331-358` -- Bind deterministic strong `SelfRoutingETag` from `(ProjectionType, SHA256(StateBytes)[..16])` into `QueryResult.Metadata.ETag` (reusing `SelfRoutingETag.Encode`).
- `src/Hexalith.EventStore.Server/Queries/SelfRoutingETag.cs:12-36` -- Reuse `SelfRoutingETag.Encode` (no signature break).
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:386-462,673-728` & `src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenancePolicy.cs:28-47` -- Reuse unchanged.
- `tests/Hexalith.EventStore.ProviderVerification/StatefulQueryRouter.cs:23-64` & `StatefulETagService.cs:5-27` -- Bind state-specific producer ETags in `StatefulQueryRouter` so `RealKestrelPactTests` passes without post-read lookup.
- `tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs:554-1680,2025-2074` -- Replace post-read lookup expectations with producer-bound and untagged-interleaving tests.
- `tests/Hexalith.EventStore.Server.Tests/Actors/EventReplayProjectionActorTests.cs` -- Add unit tests for deterministic content-bound self-routing ETag on `ExecuteQueryAsync` (same bytes, changed bytes, invalid projection type).
- `tests/Hexalith.EventStore.Server.Tests/Integration/QueryResponseProvenancePersistenceTests.cs:36-269` -- Add Kestrel + `EventStoreGatewayClient` untagged rev-1/rev-2 interleaving and producer-bound 200/304/200 tests.
- `docs/reference/query-api.md:159-195` -- Remove post-read validator fallback wording.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore/Controllers/QueriesController.cs` -- Remove L397-407 post-read `eTagService.GetCurrentETagAsync` call, validate producer `Metadata.ETag` as a wire-safe strong validator before header/body/304 emission, and keep constructor signatures warning-free -- stops detached validator attachment while preserving NFR12.
- [x] `src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs` -- In `ExecuteQueryAsync`, compute a deterministic 16-byte SHA-256 self-routing ETag from valid `ProjectionType` + `StateBytes` and pass it via `QueryResponseMetadata(ETag: ...)` -- binds replay projection validators to the returned bytes without schema changes.
- [x] `tests/Hexalith.EventStore.ProviderVerification/StatefulQueryRouter.cs` -- Bind `Metadata.ETag` directly for tagged provider states using `StatefulETagService` constants -- aligns Pact fixture with producer-bound validators.
- [x] `tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs` -- Replace post-read `IETagService` tests with producer-bound tests, cover every I/O matrix row, and assert `IETagService` is never invoked by `Submit` -- proves AC 1–3 at controller layer.
- [x] `tests/Hexalith.EventStore.Server.Tests/Actors/EventReplayProjectionActorTests.cs` -- Test deterministic self-routing ETag generation, change on state update, and omission on invalid projection type -- proves actor-level representation binding.
- [x] `tests/Hexalith.EventStore.Server.Tests/Integration/QueryResponseProvenancePersistenceTests.cs` -- Add typed + untyped Kestrel/`EventStoreGatewayClient` tests for untagged rev-1 with rev-2 advance (`200`, no ETag, preserved metadata, no follow-up `304`) and producer-bound `200`/`304`/changed `200` -- proves controller + client contract.
- [x] `docs/reference/query-api.md` -- Update Conditional Requests docs to remove post-read fallback wording -- keeps docs truthful.
- [x] `tools/phase_4_story_2_18.py`, `tools/phase_4_story_completion.py`, and `tools/phase_4_transition.py` -- Register a fixed adapter for this exact Story 2.18 supporting slice (`NFR8`, high-risk `NFR12`) for both completion targets. Bind approvals and evidence to the authenticated main revision and its root tree, including the Builds gitlink. Build the LiveSidecar project in a private workspace and require all six native Dapr 1.19.1 HTTP proof cases to pass. Reproduce the evidence during seal consumption. `tools/tests/test_phase_4_story_2_18.py` checks registration and refusal paths.

**Acceptance Criteria:**
- Given a `ProjectionBacked` read returning revision 1 without a validator while revision 2 advances, when served through `QueriesController` and `EventStoreGatewayClient`, then the response is `200` with revision 1's payload, independent projection metadata, and no header/body ETag, and a conditional follow-up carrying revision 2's tag returns `200`.
- Given an eligible `ProjectionBacked` read with a producer-bound strong validator (including `EventReplayProjectionActor`), when queried and repeated after auth and routing, then initial returns `200` + ETag, matching repeat yields `304`, changed representation yields `200`, and paging/freshness/`HandlerComputed`/`Unknown` restrictions hold.
- Given Release build and affected test suites, when executed, then all pass with zero warnings/errors.

## Implementation Notes

- The gateway validates the producer token after authorization and routing and uses the same accepted value in the response header, body metadata, and conditional comparison. Replay projections derive a self-routing validator from the selected state's bytes. The actor cache continues to use its existing invalidation stamp.
- The regression tests select revision 1, persist revision 2, and then return revision 1. The detached service fixture exposes a self-routing tag for revision 2, so its use would attach the wrong validator and permit a false `304`. Raw HTTP, typed SDK, and untyped SDK cases check the original read and the conditional retry.

## Spec Change Log

- 2026-11-28. Implemented the approved producer-bound validator design. Review strengthened the wire, cache, length-limit, and provider-state assertions and clarified the query documentation.
- 2026-11-28. Resumed review from the committed implementation. Added direct coverage for both cases of the reserved weak-validator prefix, simplified the mixed-projection check, and corrected conditional-query telemetry and documentation. The controller tests exercise the action for malformed, mixed, quoted, and legacy unquoted lists.
- 2026-11-28. Post-provisioning review pass on `f8e9662cb`. Hardened quoted conditional validator validation (`""`/`"*"`), `QueriesController` OWS trimming/logging/remarks, `EventReplayProjectionActor` remarks, Kestrel `W/v1` round-trip tests, `Control.evaluate()`/`consume()` evidence-clearing & tests, `phase_4_story_2_18` fixture Docker/port/cleanup guards, and Draft 2020-12 root `oneOf` schema coverage.

## Review Triage Log

| Finding | Verdict | Route and evidence |
| --- | --- | --- |
| Blind 1. Paging metadata on `304` | Medium | Deferred. The bodyless response has no paging carrier. This behavior predates the change, and the approved story preserves the conditional guard for explicit request paging. |
| Blind 2. Dotted opaque tags treated as self-routing | Medium | Deferred. The existing decoder accepts any nonempty suffix after a decodable prefix, which can make two quoted opaque tokens appear to name different projections. |
| Blind 3. Repeated conditional parsing | Low | Rejected. The two existing parse calls use the same bounded parser and preserve the same result. Consolidating their control flow is outside this correction. |
| Blind 4. Unnamed projection fixtures | Medium | Patch. The fixtures supplied no producer tag and could pass with the required projection-name guard removed. |
| Blind 5. Raw ETag omission | Medium | Patch. Client normalization replaces body metadata from the header. Assert both wire carriers directly alongside the typed and untyped client checks. |
| Blind 6. Replay producer transport | Medium | Patch. The Kestrel test substitutes the actor invoker and cannot prove replay actor remoting. Add a content-derived tag assertion to the existing live Dapr proof. |
| Blind 7. Cache hit may compare two null tags | Low | Patch. Assert the producer tag survives a warm hit and changes when the cache stamp invalidates the previous state. |
| Blind 8. Pact fixture service shares producer values | Low | Rejected. Controller and Kestrel tests already assert that the service receives no calls, including the regression where the service holds a later tag. The provider states preserve the consumer's established validator values. |
| Blind 9. SDK and raw HTTP wording | Low | Patch. The SDK quotes an opaque token before transmission, while the server splits bare list members at commas. Document both behaviors and the validator length limit. |
| Blind 10. Stale architecture and router description | Low | Patch. Update the pre-routing lookup description and remove the obsolete fallback claim from the router comment. |
| Blind 11. Verification section lists expected results | Low | Rejected as a code change. Actual verification and the guarded completion result are recorded during this workflow. |
| Blind 12. Review diff contains an intervening commit | False | Rejected. The workflow requires the full diff from the captured baseline. The workflow and Python fixture hunks belong to intervening commit `4505d0688c4f191fe480d10f6accf6be7644c8c0`, as confirmed by the current worktree diff. |
| Edge 1. Detached fixture tag cannot reproduce old `304` | Medium | Patch. The old service-only matcher required a self-routing tag, and the in-memory store returned a numeric token. Make the test service return a self-routing validator for the advanced persisted entry. |
| Edge 2. Client normalization masks raw ETag | Medium | Patch. Shared cause and fix with Blind 5. |
| Verification 1. Replay validator across Dapr | Medium | Patch. Shared cause and fix with Blind 6. |
| Verification 2. Inclusive 4096-character limit | Low | Patch. Exercise the maximum supported length in the producer-bound `200`, `304`, and changed `200` sequence. |
| Verification 3. Provider state coverage | Medium | Patch. Exercise the three newly tagged states with the existing real Kestrel provider test and assert their consumer-pinned status and tag. |
| Resumed Blind 1. Replay status read failure | High | Deferred. The unrelated command-recovery commit treats the Dapr store's read-failure result as confirmed absence and can replace a terminal row. |
| Resumed Blind 2. Concurrent replay status write | Medium | Deferred. The unrelated repair writes without conditioning the write on the row it observed. |
| Resumed Blind 3. Fenced replay skips status repair | Medium | Deferred. Fenced reconciliation inspects the terminal result directly. A receipt-only retry still returns 503 if the original status cannot be refreshed. |
| Resumed Blind 4. Opaque tokens with a weak prefix | Low | Patch documentation. Raw HTTP can quote these tokens, and the SDK reserves the unquoted prefix. The producer contract now documents that existing reservation. |
| Resumed Blind 5. Dotted opaque tags | Medium | Carried. Deferred under Blind 2. |
| Resumed Blind 6. Paging metadata on 304 | Medium | Carried. Deferred under Blind 1. |
| Resumed Blind 7. Deferred-work entry format | Low | Rejected. The ledger checker emits an advisory, and the documented attended build workflow appends this format for later sweep migration. |
| Resumed Blind 8. Full-stack stale ETag test | Medium | Verification blocked. The native Dapr proof passed and the Tier 3 stale ETag proof timed out during fixture initialization. |
| Resumed Blind 9. Provider fixture shares validator values | Low | Carried. Rejected under Blind 8. |
| Resumed Blind 10. Wildcard log says routing is about to start | Low | Patch. The controller logs after routing and now records that the wildcard skips comparison. |
| Resumed Blind 11. Brownfield query API matrix | Low | Patch. The matrix describes conditional ETag emission and distinguishes HTTP comparison from actor caching. |
| Resumed Edge 1. Replay status repair checks only tenant and command identity | Medium (unverified) | Deferred. The unrelated fallback lacks the actor identity check used in the intent branch. Confirm whether a compatibility or local caller can present the matching command envelope to the wrong aggregate actor. |
| Resumed Edge 2. Replay status read failure | High | Deferred. Same cause as Resumed Blind 1. |
| Resumed Edge 3. Concurrent replay status write | Medium | Deferred. Same cause as Resumed Blind 2. |
| Resumed Edge 4. Opaque tokens with a weak prefix | Low | Patch documentation. Same cause as Resumed Blind 4. |
| Resumed Edge 5. Paging metadata on 304 | Medium | Carried. Deferred under Blind 1. |
| Resumed Edge 6. Dotted opaque tags | Medium | Carried. Deferred under Blind 2. |
| Resumed Edge 7. Unused projection-type result | Low | Patch. The helper reports whether multiple projection types were found. The controller-action tests cover the responses previously checked through reflection. |
| Resumed Verification 1. Weak prefix guard can be removed undetected | Low | Patch. The prior weak-prefixed test also contained quotes. Add cases that isolate both forms of the prefix. |
| Resumed Verification 2. Replay status read failure | High | Deferred. Same cause as Resumed Blind 1. |
| Completion adapter. Source timeout and corrupt package diagnostics | Medium | Patched. Git timeouts and invalid NuGet archives produce structured story-evidence refusals. |
| Completion adapter. Docker endpoint and Redis identity | Medium | Patched. The fixture launcher checks the captured socket and requires the Redis digest reported in the evidence. |
| Completion adapter. Source or authorization changes during verification | Medium | Patched. Refused head, approval, artifact, or attempt checks clear passing evidence before returning. A genuine successful guarded write still requires authenticated approvals and seal. |
| Completion adapter. Exact case membership in the artifact contract | Medium | Patched. The schema validates the canonical six-case producer report and rejects a substituted case. |
| Completion adapter. Hosted prerequisites and fixture discovery | Medium | Open. The CiCd-owned workflows need pinned runtime provisioning for a hosted seal and separate discovery of the new local fixture suite. |
| Completion adapter. Result selector coupled to fixture XML | Low | Verified with a clean build and the real xUnit report. Local fixture XML covers malformed, missing, skipped and substituted cases. |
| Completion adapter. Untagged replay regression | Low | Existing Server tests cover the untagged interleaving. The new native evidence runs the three-response HTTP proof requested for the guard. |
| Completion adapter. Failure log detail | Low | The guard reports the failing step. Local build and xUnit logs were retained for this diagnostic. |
| Pass 3 Blind 1. Missing CI fixture step and Draft 2020-12 schema validation | Medium | Carried workflow discovery (CiCd-owned, logged under `Completion adapter. Hosted prerequisites and fixture discovery`); patched `tools/tests/check_phase_4_readiness_schema.py` to validate Story 2.18 documents via `Draft202012Validator`. |
| Pass 3 Blind 2. Pre-provisioning before diagnostics directory creation in workflow | Medium | Deferred. `.github/workflows/phase-4-high-risk-nfr-story-done.yml` is owned by `Hexalith.CiCd`; recorded in `deferred-work.md` for CiCd follow-up. |
| Pass 3 Blind 3. Permissive fixture Docker wrapper in `phase_4_story_2_18.py` | Medium | Patched. Enforced `--pull never`, `127.0.0.1:` publish binding, non-overridable owner label placed right before the pinned Redis image, and exact `inspect`/`exec`/`rm` argument shapes. |
| Pass 3 Blind 4. `CONTROL_FILES` membership and `dotnet --version` binding | False | Rejected. `subject_at` and `inventory()` bind the full authenticated `root_tree` and every tracked file blob SHA; `global.json` pins `11.0.100`, `daprd` is copied privately (`0700`) and SHA-256 verified, and images use `@sha256:` with `--pull=never`. |
| Pass 3 Blind 5. Ephemeral port collision and cleanup error masking | Low | Patched. `loopback_ports(2)` holds both sockets before releasing so placement/scheduler ports never collide, and `finally` avoids masking an active exception on cleanup refusal. |
| Pass 3 Blind 6. Passing `story_evidence` leaked on `LEVEL_MISMATCH` | Medium | Patched. Wrapped `self.prerequisites()` with `self.current_head()` in `Control.evaluate()` so `LEVEL_MISMATCH` clears `story_evidence = None` for Story 2.18. |
| Pass 3 Blind 7. Hardcoded `http_status_sequence` and live untagged coverage | False | Rejected. `TEST_SOURCE` is SHA-bound in `root_tree`/`inventory_sha256` and all 6 theory cases pass `ambiguityFailure: null`; untagged interleaving and `IETagService` non-invocation are proven in Server tests (carried from `Completion adapter. Untagged replay regression`). |
| Pass 3 Blind 8. Quoted `""` and `"*"` bypass `IsStrongETagToken`; OWS trim mismatch | Medium | Patched. Quoted `If-None-Match` candidates now validate inner tokens via `IsStrongETagToken`, `ShouldEvaluateConditionalRequest` trims `" \t"`, and controller tests cover `""` and `"*"` list members. |
| Pass 3 Blind 9. Dead `Log.TooManyIfNoneMatchValues` and stale Gate 1 log text | Low | Patched. Deleted unused EventId `1064` and updated EventIds `1062`/`1067`/`1068` messages to post-routing conditional comparison wording. |
| Pass 3 Blind 10. Undocumented compatibility `IETagService` param and replay remarks | Low | Patched. Added constructor compatibility remarks on `QueriesController` and updated `EventReplayProjectionActor` remarks to distinguish actor-cache stamps from SHA-256 HTTP validators. |
| Pass 3 Blind 11. Missing Kestrel/SDK round-trip test for `W/v1` opaque tags | Low | Patched. Added `WeakPrefixedOpaqueProducerValidator_RoundTripsQuoted304AndUnquoted200` in `QueryResponseProvenancePersistenceTests`. |
| Pass 3 Blind 12. Command-recovery replay status repair guards | High | Carried. Already deferred under `Resumed Blind 1`, `Resumed Blind 2`, and `Resumed Edge 1` (unrelated commit `f84fad626`). |
| Pass 3 Blind 13. `deferred-work.md` format and legacy entries | Low | Rejected. Format already rejected under `Resumed Blind 7`; existing ledger entries are append-only per workflow rules. |
| Pass 3 Edge 1. `LEVEL_MISMATCH` leaves `story_evidence` populated | Medium | Patched. Shared root cause and fix with Pass 3 Blind 6. |
| Pass 3 Edge 2. Caller `--label` overrides injected Docker owner label | Medium | Patched. Shared root cause and fix with Pass 3 Blind 3. |
| Pass 3 Edge 3. Fixture `--pull always`/`missing` allowed by Docker wrapper | Medium | Patched. Shared root cause and fix with Pass 3 Blind 3. |
| Pass 3 Edge 4. Default `metadata.Paging` dropped on bodyless `304` | Medium | Carried. Already deferred under `Blind 1. Paging metadata on 304`. |
| Pass 3 Edge 5. Dotted opaque validators treated as self-routing | Medium | Carried. Already deferred under `Blind 2. Dotted opaque tags treated as self-routing`. |
| Pass 3 Verification 1. `test_phase_4_story_2_18.py` not invoked in CI workflow | Medium | Carried. Already logged under `Completion adapter. Hosted prerequisites and fixture discovery` (CiCd-owned workflow). |
| Pass 3 Verification 2. Story 2.18 `Control.consume()` reconfirmation and clearing untested | Medium | Patched. Added `test_consume_reconfirmation_and_refusals_clear_story_2_18_evidence` and `test_level_mismatch_in_prerequisites_clears_story_2_18_evidence` in `tools/tests/test_phase_4_story_2_18.py`. |
| Pass 3 Verification 3. Story 2.18 JSON Schema contracts not validated via Draft 2020-12 | Medium | Patched. Shared root cause and fix with Pass 3 Blind 1 schema gap. |
| Pass 3 Verification 4. Root `oneOf` omits `#/$defs/story_2_18_evidence` | Medium | Patched. Added `{"$ref": "#/$defs/story_2_18_evidence"}` to root `oneOf` in `tools/phase-4-transition.schema.json` and validated standalone evidence in `check_phase_4_readiness_schema.py`. |
| Resumption Blind 1. Default paging on `304` | Medium | Carried. The response has no paging carrier, as recorded under Blind 1. |
| Resumption Blind 2. Dotted opaque validators | Medium | Carried. The self-routing decoder can recognize ordinary dotted tokens, as recorded under Blind 2. |
| Resumption Blind 3. Combined request header limit | Low | Patched. A default Kestrel probe rejected ten individually valid maximum-length tags before invoking the controller. The query API reference now identifies the independent request header limit. |
| Resumption Blind 4. Command-driven Tier 3 proof | Medium | Carried. The recorded attempt stopped during Aspire setup. CI runs the native projection proof and selects only the parallelization metadata test from the Tier 3 project. |
| Resumption Blind 5. Retired completion instructions in the spec | Low | Rejected as a spec rewrite. The current verification section identifies the approved replacement and labels the historical checks. |
| Resumption Blind 6. Retired high-risk workflow imports deleted modules | Medium | Deferred to CiCd. The workflow imports deleted modules before reading dispatch inputs. |
| Resumption Blind 7. Other retired workflows call deleted scripts | Medium | Deferred to CiCd with Blind 6. Their configured commands reference retired files. |
| Resumption Blind 8. CI-fix spec still lists pending closure | Low | Deferred. The follow-up spec has status `done` and an unchecked remote task. The workflow outcomes are now recorded here, and the remaining closure decision belongs in the follow-up record. |
| Resumption Blind 9. Replay status read failure | High | Carried. The unrelated repair treats a failed Dapr status read as absence, as recorded under Resumed Blind 1. |
| Resumption Blind 10. Concurrent replay status write | Medium | Carried. The unrelated repair writes without a condition on the observed row, as recorded under Resumed Blind 2. |
| Resumption Blind 11. Replay actor identity check | Medium | Carried. The unrelated no-intent repair lacks the actor identity check, as recorded under Resumed Edge 1. |
| Resumption Edge 1. Default paging on `304` | Medium | Carried. A bodyless `304` drops producer paging, as recorded under Blind 1. |
| Resumption Edge 2. False mixed-projection detection | Medium | Carried. A distinct decodable prefix on a dotted opaque token can skip comparison, as recorded under Blind 2. |
| Resumption Edge 3. Former completion adapter in the task list | Low | Rejected as a spec rewrite. The historical task is complete and the current verification identifies its retirement. |
| Resumption Verification 1. Valid opaque `!` token | Low | Patched. Existing cases could pass if the `!` grammar arm were removed. The producer-bound sequence now checks `revision!` in both response carriers and on matching revalidation. |
| Resumption Verification 2. Retired workflow imports | Medium | Deferred to CiCd with Blind 6. Importing `phase_4_story_2_18` from `tools` raises `ModuleNotFoundError`. |

## Verification

### Resumed review and current completion requirements

- The [approved governance change](../planning-artifacts/sprint-change-proposal-2026-11-29.md) supersedes the adapter, seal, cooldown, and issue-comment instructions recorded in the original spec and verification history below. Completion uses a GitHub pull request, required checks on its exact SHA, and explicit maintainer approval or merge.
- The original implementation commit `056c24dc2fd3d308a3d8d56eb41dee7881b223a7` had cancelled [CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46223431029) and [Integration Tests](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46223430703) runs. The follow-up `21c2453791c309aad5898bdff18d6e7055610d3d` fixed the two Server.Tests failures and passed both workflows. The reported counts were 8,745 Server tests passed with 25 skipped, 2,500 Client tests passed with 2 skipped, and all 83 Provider Verification tests passed. Live Sidecar passed 342 tests with 4 skipped, including all six native HTTP cases for this story. [CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46256477561) · [Integration Tests](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46256477028)
- At `611c4b68ae05920b34d129f3883ff93eaf2a23a3`, `dotnet build Hexalith.EventStore.slnx --no-restore --configuration Release -warnaserror` passed in CI. The workflow ran `dotnet test "tests/$name" --no-build --configuration Release --results-directory "TestResults/$name" --report-xunit-trx --report-xunit-trx-filename "$name.trx"` individually for each test project. Server, Client, and Provider Verification reported 8,797, 2,504, and 83 passes respectively, with zero failures and 25, 2, and 0 skips. [CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46471575000)
- The Live Sidecar job on the same SHA ran `dotnet test tests/Hexalith.EventStore.Server.LiveSidecar.Tests/ --configuration Release --no-restore --results-directory TestResults/live-sidecar --report-xunit-trx --report-xunit-trx-filename live-sidecar-results.trx --coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml -p:UseHexalithProjectReferences=false`. It reported 342 passes, zero failures, and 4 skips, including six passes for the native HTTP conditional query proof. [Integration Tests](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46471573584)
- In a disposable checkout of `611c4b68ae05920b34d129f3883ff93eaf2a23a3`, `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -warnaserror -m:4` passed with zero warnings and errors. `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*QueriesControllerTests' -class '*EventReplayProjectionActorTests' -class '*QueryResponseProvenancePersistenceTests'` passed 241 tests with zero failures or skips. An initial run with the assembly outside the checkout failed 20 cases because the fixtures resolve the solution and gateway content from the assembly path.
- After applying the review test patch to the same SHA and then to branch base `bec7277e0e44e061acdbe5c4ede8cec77d666c08`, the same Release build passed with zero warnings and errors on both bases. The same test command passed 242 tests with zero failures or skips on both. `git diff --check` and `bash scripts/check-committed-files.sh` passed in the working tree.
- The implementation and CI follow-up landed as direct pushes. No associated pull request or maintainer PR approval was found. The spec stays `in-review`, the sprint row stays `review`, and the superseded tracking issue remains open pending closure. [Issue #410](https://github.com/Hexalith/Hexalith.EventStore/issues/410)

### Verification history under the former completion process

**Commands:**

- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` uses the repository's enabled NuGet audit.
- `dotnet test --project tests/<project>/<project>.csproj -c Release --no-build --no-restore` runs each of the six requested suites after the solution build. The Server run uses the pinned signed Tenants Contracts 7.0.0 archive in a private fixture package root.
- `dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -method '*NativeQueryRegisteredActorsAndLifecycleKeepActualChannelCatalogAndMethodBoundaries'` passed all six cases using the pinned Dapr 1.19.1 runtime. This checks the expected content-derived tag after persisted actor reactivation and native remoting.
- `python3 -B tools/validate-phase-4-story-completion.py --spec _bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md --target <spec|tracker> --write` checks the guarded completion transition for both the spec and sprint tracker.

**Results on the reviewed tree (`e0c9cd5fc02cff0266a729a6ea71f163535bbc2b`)**

- Release solution build (`dotnet build Hexalith.EventStore.slnx -c Release -warnaserror`) passed with zero warnings and errors on both the pre-commit reviewed tree and the clean commit `e0c9cd5fc02cff0266a729a6ea71f163535bbc2b`. The focused Server matrix passed 534 cases without skips, and `git diff --check` passed.
- Server passed 8,653 cases with 25 existing skips. Client passed 2,490 with two existing skips. Query Routing passed 15, REST API Generators passed 320, and Sample passed 268, all without failures or skips.
- `dotnet test --project tests/Hexalith.EventStore.ProviderVerification.Tests/Hexalith.EventStore.ProviderVerification.Tests.csproj -c Release --no-build --no-restore` passed all 83 cases (0 failed, 0 skipped) on the clean checkout of `e0c9cd5fc02cff0266a729a6ea71f163535bbc2b`, including `ObserveLive_RecordsCurrentProvenanceWithoutInventingApproval` and all real Kestrel Pact cases.
- The standalone Aspire baseline started but `timeout 35s aspire wait eventstore --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` timed out while the `security` resource was unhealthy. The AppHost was stopped after inspection.
- Both guarded completion commands (`--target spec --write` and `--target tracker --write`) exited 1 with `ADAPTER_UNAVAILABLE` for `NFR12`. Completion requires a registered story-owned NFR12 evidence adapter, fresh authenticated `product-owner` and `test-owner` approvals, and a completed CI evaluation seal from `.github/workflows/phase-4-high-risk-nfr-story-done.yml` on the published `main` head. The spec remains `in-review` and the sprint row stays `in-progress`.

**Resumed review verification**

- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror -m:4` passed with zero warnings and errors in a disposable checkout at `00cd57ad52ef1ab58ed489639ff1d3589d078e33` with the review patch. The final Server test project build and its 240-case focused selection also passed after the controller tests were updated and the concurrent command-replay test commit `f29390dc9b1858f7c150403fb33fbfce833fec12` reached `main`.
- The full Release Server rerun on `f29390dc9b1858f7c150403fb33fbfce833fec12` with the final review patch passed 8,656 cases with 25 existing skips and no failures. It used the SHA-pinned signed Tenants Contracts 7.0.0 fixture in a private package root.
- The Release Client suite passed 2,490 cases with two existing skips. Query Routing passed 15, REST API Generators passed 320, and Sample passed 268. All six native Dapr cases passed again with the pinned 1.19.1 runtime.
- Provider Verification passed 82 of 83 cases on the review patch, including Pact. The only failure was `ObserveLive_RecordsCurrentProvenanceWithoutInventingApproval`. Its provenance check requires a clean committed provider tree. All 83 cases passed in the starting committed workspace.
- `EVENTSTORE_DAPR_RUNTIME_PROFILE=1.19.1 dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Release/net11.0/Hexalith.EventStore.IntegrationTests.dll -class '*HttpStaleETagProofE2ETests'` failed during `AspireContractTestFixture` initialization before the query ran. The writer-protocol setup timed out waiting for EventStore health, and the route-catalog readiness check reported `configuration-missing`. The standalone Aspire baseline also timed out waiting for `eventstore` because `security` was unhealthy. That AppHost was stopped.
- Fresh guarded writes for the spec and tracker both exited 1 with `ADAPTER_UNAVAILABLE` for NFR12 and preserved the open statuses.

### Review Findings

- [x] [Review][Patch] Preserve HTTP revalidation for opaque producer tokens beginning with `W/` or `w/` [src/Hexalith.EventStore/Controllers/QueriesController.cs:624]. Medium. The owner chose to retain compatibility. Emit valid opaque producer tokens such as `W/v1` in both response carriers and allow an exact quoted conditional match. Keep rejecting weak HTTP syntax such as `W/"v1"` and preserve the SDK's existing input behavior. Cover emission, quoted matching, and weak syntax rejection, and align the query reference with the accepted grammar. Blind Hunter and Acceptance Auditor.
- [x] [Review][Patch] Verify persisted replay validators through the authorized public HTTP route [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/NativeActorCatalogLiveTests.cs:393]. Medium. The Dapr proof ends at the actor invoker and Kestrel substitutes the invoker. The existing full-stack test stopped at fixture startup. Exercise an initial tagged `200`, matching `304`, and changed tagged `200` against a real replay actor through the installed query router. Blind Hunter, Verification Gap Reviewer, and Acceptance Auditor.
- [x] [Review][Patch] Document the SDK's behavior for non-ASCII conditional inputs [docs/reference/query-api.md:165]. Low. The default .NET transport rejects a validator such as `modèle` before sending. The revised reference promises an unconditional request. Describe the supported input and the limit of that fallback. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] Cover valid boundary and missing replay projection names [tests/Hexalith.EventStore.Server.Tests/Actors/EventReplayProjectionActorTests.cs:374]. Low. The tests cover 101 characters and leave the accepted 100-character boundary untested. The current null theory row supplies a 101-character name, leaving an actual missing name untested. Blind Hunter and Verification Gap Reviewer.
- [x] [Review][Patch] Update the self-routing validator helper documentation [src/Hexalith.EventStore.Server/Queries/SelfRoutingETag.cs:6]. Low. The replay producer passes a digest as the suffix. The HTTP controller uses the decoded type for conditional comparison and routes independently. The helper still describes only GUIDs and locating an ETag actor. Blind Hunter.
- [x] [Review][Defer] Preserve default paging evidence on a matching conditional request [src/Hexalith.EventStore/Controllers/QueriesController.cs:403] — deferred: medium, pre-existing. A bodyless `304` has no paging carrier when the request omits paging and the producer supplies default paging. Already recorded in the deferred-work ledger. Blind Hunter and Edge Case Hunter.
- [x] [Review][Defer] Distinguish dotted opaque tokens from self-routing validators [src/Hexalith.EventStore/Controllers/QueriesController.cs:609] — deferred: medium, pre-existing. The decoder can interpret different opaque prefixes as different projections and skip a valid match. Already recorded in the deferred-work ledger. Blind Hunter and Edge Case Hunter.

#### Verification on `0fa8662f616c9af764128afc9ddf91d38b5d255c`

- Release builds for Server.Tests and ProviderVerification.Tests passed with warnings as errors. The focused Server selection passed 232 cases across `QueriesControllerTests`, `EventReplayProjectionActorTests`, and `QueryResponseProvenancePersistenceTests`. Provider Verification passed all 83 cases from a clean checkout with the pinned Builds and FrontComposer checkouts.
- Running `python3 -B tools/validate-phase-4-story-completion.py --spec _bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md --target spec` exited 1 with `ADAPTER_UNAVAILABLE` for NFR12. The story requires its evidence adapter, authenticated approval, and a completed CI seal.

#### Patch verification on `9212c1a4a` plus the review edits

- Scoped Release builds for Server.Tests, Server.LiveSidecar.Tests, and ProviderVerification.Tests passed with `-warnaserror` and zero warnings or errors.
- The focused Server selection passed all 236 controller, replay actor, and persistence cases. All 13 real Kestrel Pact tests passed.
- With `EVENTSTORE_DAPR_RUNTIME_PROFILE=1.19.1`, all nine `NativeActorCatalogLiveTests` cases passed. Six exercise the public HTTP route with an authenticated UI principal against two persisted replay actor revisions. The requests return a tagged `200`, a bodyless `304` for the matching tag, and a tagged `200` for the changed bytes after actor reactivation.
- The isolated general AppHost started, but `aspire wait eventstore --timeout 20` timed out while the Keycloak `security` resource was unhealthy. The AppHost was stopped. The native Dapr proof uses its own gateway and sidecar.
- Both guarded completion commands with `--target spec --write` and `--target tracker --write` exited 1 with `ADAPTER_UNAVAILABLE` for NFR12. The spec and sprint tracker are both `in-progress`.

#### Completion adapter verification

- The private Release build and all six native Dapr 1.19.1 HTTP cases passed in a clean local diagnostic at `74b251e87f625b3453c36cd03d3ec7c991277485`, using Builds `388e2f73887dbac852fac21cd7f917ef38726eab`. Each case verifies tagged `200`, bodyless `304`, and changed tagged `200` after replay-actor reactivation. The guard requires a completed authenticated run on the published revision.
- The review follow-up passed all 13 adapter tests, including schema validation, and ran the stricter Docker wrapper against the real pinned Redis image with owned cleanup.
- Both completion validator writes now exit 1 with `SEAL_MISSING`. The spec and tracker stay `in-progress`. The dedicated runner needs the pinned Dapr binary and Docker images, followed by role-bound `product-owner` and `test-owner` approvals and completed evaluation seals for the two completion targets.

#### Post-provisioning review patch verification on `f8e9662cb` plus review edits

- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror -m:4` passed with 0 warnings and 0 errors; `git diff --check` passed.
- Focused Release Server suite (`QueriesControllerTests`, `EventReplayProjectionActorTests`, `QueryResponseProvenancePersistenceTests`) passed 241/241 (0 failed, 0 skipped). `Client.Tests` passed 2,490 (0 failed, 2 existing skips); `QueryRouting.Tests` passed 15/15; `RestApi.Generators.Tests` passed 322/322; `Sample.Tests` passed 268/268; `RealKestrelPactTests` passed 13/13.
- Native Dapr 1.19.1 `LiveSidecar.Tests` (`*NativeQueryRegisteredActorsAndLifecycleKeepActualChannelCatalogAndMethodBoundaries`) passed 6/6 (0 failed, 0 skipped).
- Phase 4 Python and Draft 2020-12 suites passed: `test_phase_4_story_2_18.py` (16/16), `test_phase_4_story_completion.py` (36/36), `test_phase_4_transition.py` (67/67), and `check_phase_4_readiness_schema.py` (3/3).
- Guarded completion writes (`--target spec --write` and `--target tracker --write`) both exited `1` with `SEAL_MISSING`. Spec remains `in-review` and sprint tracker advanced to `review` pending fresh `product-owner`/`test-owner` approvals and a completed `phase-4-high-risk-nfr-story-done.yml` evaluation seal on `main`.

#### Rejected

- Blind Hunter, low. Pact repeats a consumer-pinned token in independent provider states. The coordinator allows one expected state per interaction. The Kestrel progression test already changes the persisted representation and verifies that its validator changes.
- Acceptance Auditor, low. Pact variants exercise isolated compatibility expectations. The AC2 state transition uses separately persisted revisions and independent validators in the Kestrel proof.
- Blind Hunter, low. The 4096-character bound is covered by the controller's `200`, `304`, and changed `200` sequence. HTTP transport and SDK normalization have separate Kestrel coverage. Adding a dedicated maximum-length Kestrel fixture would duplicate the matrix without evidence of a transport boundary at that length.
- Blind Hunter, false after rerun. The clean reviewed commit now has a passing 83-case Provider Verification run, including the provenance assertion.

#### Code Review Pass (2026-11-30)

- [x] [Review][Patch] Invalidate `CachingProjectionActor` in-memory cache when `EventReplayProjectionActor` mutates or rolls back persisted projection state [src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:78-107,140-196,228-267]. High. `ClearPublicationCacheAsync` clears only Dapr's `StateManager` cache, leaving `CachingProjectionActor._payloadCache` holding the previous payload and Story 2.18 HTTP validator whenever `NotifyProjectionHintsAsync` is async/fail-open or omitted (`RollbackProjectionAsync`), which can serve stale state and false `304 Not Modified` on a warm actor. Add a `private protected void InvalidateCache()` hook on `CachingProjectionActor`, invoke it after state mutations/rollbacks in `EventReplayProjectionActor`, and verify warm-actor reads without deactivation. Blind Hunter.
- [x] [Review][Patch] Clean up stale `Stage=ETagPreCheckMiss` message and hardcoded `(true, true)` parameters on `QueriesController` EventId 1063 [src/Hexalith.EventStore/Controllers/QueriesController.cs:458,770-774]. Low. Update the wildcard-skip log event to match the post-routing `ConditionalETag*` naming and drop the constant `HasCurrentETag`/`HasIfNoneMatch` parameters. Blind Hunter.
- [x] [Review][Patch] Log a safe diagnostic when `QueriesController` drops an invalid non-null producer ETag [src/Hexalith.EventStore/Controllers/QueriesController.cs:390-393]. Low. Emit a structured log (without raw validator text) when a `ProjectionBacked` response supplies a non-null `Metadata.ETag` that fails `IsStrongETagToken` so misconfigured adapters do not degrade silently. Blind Hunter.
- [x] [Review][Patch] Document legacy unquoted self-routing `If-None-Match` compatibility in the query API reference [docs/reference/query-api.md:159]. Low. Clarify that while raw HTTP callers should send quoted entity tags, unquoted self-routing validators remain accepted for compatibility whereas unquoted opaque tokens do not match. Blind Hunter.
- [x] [Review][Patch] Correct stale `/projections/changed` auth/stamp wording and add missing `500`/`501` status/OpenAPI declarations [docs/brownfield/architecture.md:168, docs/brownfield/api-contracts.md:36,50, src/Hexalith.EventStore/Controllers/QueriesController.cs:213-220]. Low. `ProjectionNotificationController` requires `SidecarChannelPolicy` (never anonymous), and `POST /api/v1/queries` also returns `500` and `501` ProblemDetails. Blind Hunter.
- [x] [Review][Patch] Deduplicate projection-type validation between `EventReplayProjectionActor` and `CachingProjectionActor` [src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:365, src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs:202-203]. Low. Share `private protected static bool IsValidProjectionType` from `CachingProjectionActor` so base and derived projection-name rules cannot diverge. Blind Hunter.

##### Patch verification (2026-11-30)

- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -warnaserror -m:4` passed with 0 warnings and 0 errors.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*QueriesControllerTests' -class '*EventReplayProjectionActorTests' -class '*QueryResponseProvenancePersistenceTests' -class '*CachingProjectionActorTests'` passed 281/281 (0 failed, 0 skipped), including warm-actor cache invalidation on `UpdateProjectionAsync`/`PromoteProjectionAsync`/`RollbackProjectionAsync`, EventId 1065 safe diagnostic logging, and `500`/`501` OpenAPI declarations.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*EventReplayProjectionActor*' -class '*ProjectionRebuild*' -class '*ReplayPublication*'` passed 269/269 (0 failed, 0 skipped).
- `git diff --check` and `bash scripts/check-committed-files.sh` passed. Spec remains `in-review` and sprint status remains `review` pending PR creation, green required CI on the commit SHA, and maintainer approval/merge.
- [x] [Review][Defer] Align `SafeDenialQueryRouter` with `QueryAdapterFailureClassifier` for case-insensitive `Forbidden` and colon-suffixed `missing-projection-state` [src/Hexalith.EventStore.Server/Queries/SafeDenialQueryRouter.cs:71-73] — deferred: high, pre-existing (introduced by Story 2.19 commit `a318c0d8f`, outside Story 2.18 scope). `SafeDenialQueryRouter` compares with `StringComparison.Ordinal` and without suffix stripping, so lowercase `"forbidden"` on an opted-in safe-denial route bypasses canonicalization and leaks HTTP `403` instead of `404`. Blind Hunter.
- [x] [Review][Defer] Distinguish dotted opaque tokens from self-routing validators in `SelfRoutingETag.TryDecode` [src/Hexalith.EventStore.Server/Queries/SelfRoutingETag.cs:45-105, src/Hexalith.EventStore/Controllers/QueriesController.cs:606-624,669-679] — deferred: medium, pre-existing (already tracked in `deferred-work.md`). Permissive prefix/suffix decoding both causes false mixed-projection skips on quoted dotted opaque lists (`"ab.1","cd.2"`) and lets unquoted dotted opaque tokens (`v1.0`) pass `TryGetConditionalValidators` and return `304`. Blind Hunter and Edge Case Hunter.
- [x] [Review][Defer] Preserve safe `ex.GetType().Name` in `QueryRouter.ActorInvocationFailed` logs [src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:269-273,575-589] — deferred: medium, pre-existing (introduced by Story 2.19 commit `a318c0d8f`, outside Story 2.18 scope). `ProtectedDataDiagnosticRedactor.RedactException` emits an identical constant string for all non-protected exceptions, preventing operators from distinguishing timeout, RPC, and invocation failures. Blind Hunter.
- [x] [Review][Defer] Tighten `EventStoreGatewayClient.NormalizeIfNoneMatch` for quoted empty/wildcard/oversized tags and non-obs-text Unicode [src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:388,693-728] — deferred: low, pre-existing in untouched client file outside Story 2.18 scope. Quoted `""`, `"*"`, and >4096-char strings pass `EntityTagHeaderValue.TryParse` (server safely returns `200`), and unquoted non-obs-text Unicode (e.g., `☃`) throws `FormatException` in `ParseAdd` instead of sending an unconditional request. Blind Hunter.

##### Rejected (2026-11-30)

- Blind Hunter, low (rejected): Identity-admitted `Cache-Control: no-store` responses are not excluded from ETag emission/304 (`QueriesController.cs:333-350,390-444`). All installed `IdentityOperationCatalog` queries (`ResolvePartyIdentity`, `ResolveHumanActorBindingAt`) are `HandlerComputed` with structured payloads (never `ProjectionBacked` or conditional-eligible), and adding a guard for an unreached state predating Story 2.18 is not warranted.
- Blind Hunter, false (rejected): Dead `IETagService` constructor dependency and unused `StatefulETagService` wiring (`QueriesController.cs:75-106`, `ProviderVerificationControllerActivator.cs:33`). Retaining both `QueriesController` constructor signatures with `IETagService` is an explicit frozen Story 2.18 NFR12 compatibility requirement, and `IETagService` non-invocation is already asserted across controller and Kestrel persistence tests.
- Blind Hunter, false (rejected): Missing 10-validator boundary test and multi-header `If-None-Match` Kestrel test (`QueriesControllerTests.cs`, `QueryResponseProvenancePersistenceTests.cs`). `Submit_TenOpaqueProducerValidatorsWithMatch_Returns304` (`QueriesControllerTests.cs:640-651`) already covers the 10-validator bound returning `304`, and decompiled .NET 11 `HeaderModelBinder` binds `string` via `request.Headers[headerName].ToString()`, comma-joining multiple `If-None-Match` header lines without dropping values.
- Edge Case Hunter, false (rejected): `ConditionalValue<ProjectionState>` with `HasValue == true` and `Value == null` throws NRE in `EventReplayProjectionActor.ExecuteQueryAsync` (`EventReplayProjectionActor.cs:352-359`). No write path persists `null` under `ProjectionStateKey` (`UpdateProjectionAsync`, `PromoteProjectionAsync`, and `PromoteReplayAsync` guard non-null state, and `RollbackProjectionAsync` removes the key when `PreviousState is null`); failing loudly on out-of-band state corruption is not a defect.

#### Code Review Pass (2026-12-01)

- [x] [Review][Patch] Invalidate warm actor cache centrally in `SavePublicationStateAsync` `finally` when `modelChanged` is true so lost-committed-response throws and idempotent retries cannot serve stale state or false `304` [src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.Measurement.cs:65-98]. High. `InvalidateCache()` is currently invoked only after `SavePublicationStateAsync()` / `SaveRebuildStateAsync()` returns normally (or after `InspectProjectionRebuildAsync` succeeds in `PromoteReplayAsync`'s `catch`), so a lost-committed-response throw leaves `CachingProjectionActor._payloadCache` stale and subsequent idempotent promote/rollback/replay retries return early without invalidating the cache. Calling `if (modelChanged) InvalidateCache();` inside `SavePublicationStateAsync`'s `finally` covers every persisted-state mutation path and removes the five scattered call sites. Blind Hunter, Edge Case Hunter, Verification Gap Reviewer, and Acceptance Auditor.
- [x] [Review][Patch] Add warm-actor cache invalidation tests for `PromoteReplayAsync` (normal, lost-committed-save recovery, and failed-readback retry) and `RollbackProjectionAsync` with `PreviousState == null` [tests/Hexalith.EventStore.Server.Tests/Actors/EventReplayProjectionActorTests.ReplayPublication.cs]. Medium. Neither path in `PromoteReplayAsync` has any warm-actor `QueryAsync` invalidation test (deleting both `InvalidateCache()` lines leaves all tests green), and `RollbackProjectionAsync` with `PreviousState == null` (returning `MissingProjectionState` on the next warm read) is uncovered. Blind Hunter, Verification Gap Reviewer, and Acceptance Auditor.
- [x] [Review][Patch] Assert `ProblemDetails` type and `application/problem+json` content type in `Submit_DeclaresProblemDetailsProducesResponseTypesFor500And501` [tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs:1915-1925]. Medium. The test currently checks only `attr.StatusCode`, so removing `typeof(ProblemDetails)` or `"application/problem+json"` leaves it passing. Blind Hunter and Verification Gap Reviewer.
- [x] [Review][Patch] Re-run Release solution build (`Hexalith.EventStore.slnx`) and affected test suites (`Server.Tests`, `Client.Tests`, `ProviderVerification.Tests`, `Server.LiveSidecar.Tests`) after production edits (AC3) [src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs]. Medium. Commit `2371f334f` modified four production C# files but only built `Server.Tests` and ran filtered subsets. Acceptance Auditor.
- [x] [Review][Patch] Raise `Log.InvalidProducerETagOmitted` (EventId 1065) from `LogLevel.Debug` to `LogLevel.Warning` [src/Hexalith.EventStore/Controllers/QueriesController.cs:783-787]. Low. Misconfigured adapters emitting non-strong ETags remain invisible under default production `Information`/`Warning` log levels (unlike sibling `CachingProjectionActor` EventIds 1075/1076). Blind Hunter.
- [x] [Review][Patch] Strengthen EventId 1065 diagnostic test assertions and add coverage for renamed EventId 1063 (`WildcardIfNoneMatchSkipped`) [tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs:1897-1941]. Low. Capture `LogLevel` and structured state properties in `RecordingQueriesLogger`, assert inner-token non-leakage, `LogLevel.Warning`, omitted response ETags, non-emission on `null`/valid tags, and verify EventId 1063 on `If-None-Match: *`. Blind Hunter.
- [x] [Review][Patch] Remove redundant null/whitespace checks before `IsValidProjectionType` and add XML docs to `CachingProjectionActor.IsValidProjectionType` [src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs:94-95,130-131,210-211]. Low. `IsValidProjectionType(string?)` now checks `!string.IsNullOrWhiteSpace` internally, and the `private protected` helper lacks XML docs unlike its sibling `private protected` members. Blind Hunter.
- [x] [Review][Patch] Document direct local warm-actor cache invalidation in `EventReplayProjectionActor` XML remarks and `docs/brownfield/architecture.md` [src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:28-33]. Low. Both still describe actor-cache invalidation exclusively via `ETagActor` stamp changes. Blind Hunter.
- [x] [Review][Patch] Add `status: open` to the six newly added `deferred-work.md` entries and fix the stale `QueriesController.cs:678-679` line reference to `685-686` [_bmad-output/implementation-artifacts/deferred-work.md:7026-7050]. Low. The six new entries emit `dw6-unclassified-legacy-advisory` in `scripts/check-deferred-work.py`, and the line reference shifted after this diff. Blind Hunter.
- [x] [Review][Defer] Invoke `NotifyProjectionHintsAsync` in `RollbackProjectionAsync` so `ETagActor` stamp rotation and SignalR refresh hints fire on rollback [src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:230-270] — deferred: medium, pre-existing (rollback notification omission predates Story 2.18; local warm-actor cache is invalidated and HTTP ETags are content-derived). Blind Hunter.

##### Patch verification (2026-12-01)

- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror -m:1 --no-restore` passed with 0 warnings and 0 errors.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*QueriesControllerTests' -class '*EventReplayProjectionActor*' -class '*QueryResponseProvenancePersistenceTests' -class '*CachingProjectionActorTests' -class '*ProjectionRebuild*' -class '*ReplayPublication*' -class '*OpenApiSpecTests'` passed 498/498 (0 failed, 0 skipped), including the 290/290 focused selection covering centralized `SavePublicationStateAsync` cache invalidation on lost-committed-response saves and idempotent retries, `PromoteReplayAsync` warm-actor invalidation, `RollbackProjectionAsync` with `PreviousState == null`, EventId 1065 (`LogLevel.Warning`) and 1063 diagnostics, and `500`/`501` `ProblemDetails` content-type assertions.
- `Hexalith.EventStore.Client.Tests` passed 2,504 (2 existing skipped, 0 failed); `Hexalith.EventStore.QueryRouting.Tests` passed 17/17; `Hexalith.EventStore.RestApi.Generators.Tests` passed 322/322; `Hexalith.EventStore.Sample.Tests` passed 268/268; `Hexalith.EventStore.ProviderVerification.Tests` (`*RealKestrelPactTests`) passed 13/13.
- Native Dapr 1.19.1 `Hexalith.EventStore.Server.LiveSidecar.Tests` (`*NativeQueryRegisteredActorsAndLifecycleKeepActualChannelCatalogAndMethodBoundaries`) passed 6/6 (0 failed, 0 skipped).
- `git diff --check` and `bash scripts/check-committed-files.sh` passed. Spec remains `in-review` and sprint tracker remains `review` pending PR creation, green required CI on the commit SHA, and maintainer approval/merge (never write `status: done` directly).

##### Rejected (2026-12-01)

- Blind Hunter, false (rejected): `CachingProjectionActor.InvalidateCache()` does not reset `_discoveredProjectionType` (`CachingProjectionActor.cs:31-33,205-208`). DAPR actor IDs are partitioned by `projectionType` (`QueryActorIdHelper.DeriveActorId`), and keeping `_discoveredProjectionType` immutable until actor deactivation is an intentional, tested invariant (`CachingProjectionActor.cs:112`, `CachingProjectionActorTests.QueryAsync_FlipFloppingProjectionType_FirstDiscoveryWins`).
- Blind Hunter, low (rejected): Misplaced `[Review][Defer]` bullets, stale line offsets, and omitted `PromoteReplayAsync` scope text in `spec-2-18` (`spec-2-18-bind-conditional-queries-to-the-returned-representation.md:265-284`). Rejected per review triage rule against findings whose fix is editing the spec under review (the AC3 verification-coverage gap is tracked separately above).
