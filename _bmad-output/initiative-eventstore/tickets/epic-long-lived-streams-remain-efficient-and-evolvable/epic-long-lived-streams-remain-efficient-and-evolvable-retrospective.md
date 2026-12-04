---
epic: epic-long-lived-streams-remain-efficient-and-evolvable
title: Long-Lived Streams Remain Efficient and Evolvable — retrospective
---

# Retrospective

## Source: epic-6-retro-2026-10-10.md

# Epic 6 Retrospective: Bounded Cost and Event Evolution

## Epic summary

Epic 6 was selected by the user. The sprint-status completeness check found 11 story keys and three unfinished stories: `6-2-folded-snapshot-implementation`, `6-3-projection-delivery-cost-and-sequence-guard-spec`, and `6-4-projection-cost-and-sequence-guard-implementation`. The user confirmed proceeding with an unfinished-epic retrospective. The machine verdict is therefore `rejected`.

**Declared gate.** The epic says all three runtime outcomes, Stories 6.2, 6.4, and 6.6, must finish before it can claim delivered value (`_bmad-output/planning-artifacts/epics.md:4842-4846`; `_bmad-output/implementation-artifacts/epic-6-context.md:1-9`). The completed 6.1, 6.3, and 6.5 specification gates do not count as runtime delivery. Story 6.1 approved a 4096-byte folded-snapshot envelope bound, but 6.2 remains backlog (`epics.md:4864,4927`); 6.3's approval artifact is absent, leaving 6.4 unauthorized (`epics.md:4992,5060`).

**Diff range.** `c6efdbba^..HEAD` includes the first Story 6.1 artifact commit (`c6efdbba`, 2026-09-08) through the latest Story 6.7 change (`f2b480b6`, 2026-10-10). The `git_evidence.py` pre-pass measured 443 commits and 35 merges, of which 28 first-parent merges were measured. It reported 15,485 changed paths. This range overlaps other epics and release work; none of its aggregate churn is attributed to Epic 6. Subject matching undercounts story commits because history uses `6.6`, `Story 6.6`, `6-6`, and unscoped subjects; path-specific logs and the story artifacts supply the narrower provenance. Seven merges were not measured by the script, and binary revisions are excluded from line counts. The Phase 2 code review uses an explicitly narrowed 15-file diff from `75a08f00^..HEAD`, covering principal Story 6.6 seams and the Story 6.7 guard.

| Evidence | Inventory |
| --- | --- |
| Epic contract | Available: `_bmad-output/planning-artifacts/epics.md:4842-5360`, with declared acceptance criteria for all 11 stories. |
| Story artifacts | Available for completed Stories 6.1, 6.5, 6.5a–6.5d, 6.6, and 6.7 under `_bmad-output/implementation-artifacts/`. The 6.5a–6.5d `-2`/`-3` artifacts carry `done`; earlier candidate copies are retained. No implementation artifact is expected yet for backlog 6.2–6.4. |
| Sprint tracking | Available: `_bmad-output/implementation-artifacts/sprint-status.yaml:255-272`; `epic-6` is `in-progress`, the three named stories are `backlog`, and the retrospective key was `optional`. |
| Architecture and PRD | Available: `_bmad-output/planning-artifacts/architecture.md` and `prd.md`; the epic's compiled context is `_bmad-output/implementation-artifacts/epic-6-context.md`. |
| Previous retrospectives | Epic 3 is available at `_bmad-output/implementation-artifacts/epic-3-retro-2026-09-07.md`. No Epic 4 or 5 retrospective exists in the implementation-artifacts tree. Prior open action items are in sprint status. |
| Session records | Two Story 6.6 checkpoint documents survive under `_bmad-output/implementation-artifacts/archive/story-6-6-first-attempt/`. No general conversation logs for the other stories were found; process analysis is limited to the artifacts and commits. |

## Findings

### Aggregate and contract reconciliation

**AGG-1 — two required runtime outcomes are absent.** The declared epic delivery rule requires 6.2, 6.4, and 6.6, whereas sprint status has 6.2, 6.3, and 6.4 in backlog (`epics.md:4846`; `sprint-status.yaml:255-272`). The automatic snapshot path still passes a history-bearing `DomainServiceCurrentState` to `SnapshotManager.CreateSnapshotAsync` (`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:1295-1302,1410-1420`), which persists its protected `State` in `SnapshotRecord` (`src/Hexalith.EventStore.Server/Events/SnapshotManager.cs:56-77`). The live projection path still calls `GetEventsAsync(0)` before deciding whether it is already current (`src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:124-135`). The missing 6.3 approval artifact also blocks starting 6.4 (`epics.md:4992,5060`). **Disposition:** fix now through the outstanding stories. **Upstream lesson:** keep readiness gates and runtime outcomes distinct in release claims, as the epic's delivery rule already requires.

**AGG-2 — Story 6.6 has one explicit acceptance/design divergence.** Declared AC4 requires startup failure when a versioned event type is not serialized as JSON (`epics.md:5256-5267`). The story's review record explicitly calls that bullet "unmet by design choice" and relies on write-time refusal instead (`spec-6-6-event-versioning-and-upcasting-implementation-3.md:131`; `src/Hexalith.EventStore.DomainService/BoundedV1WireResultAdmission.cs:44`). Story 6.6 is nevertheless `done` (`sprint-status.yaml:269`). This is a documented deviation, not an inferred runtime failure. **Disposition:** fix now by obtaining an owner decision to implement startup detection or reconcile the declared criterion. **Upstream lesson:** owner-approved scope changes must update the governing acceptance text before a story is closed.

**AGG-3 — the 6.7 review does not cover the current page bytes.** The owner attested digest `babd1cd1…` (`spec-6-7-aot-and-trimming-posture-reference.md:134-135`). A later change produced digest `99395b0a…`, and the story itself says re-attestation is pending (`:136-141`); `sha256sum docs/reference/aot-and-trimming-posture.md` returned that latter digest. The story's acceptance criteria require the page digest and owner review together (`:83-84`), but sprint status says 6.7 is `done` (`sprint-status.yaml:271`). **Disposition:** fix now; ask the named owner to review and attest the current bytes. **Upstream lesson:** content-bound approvals need a final digest check after follow-up edits.

**AGG-4 — the planning record for 6.7 is stale.** `epics.md:5356` still calls 6.7 "Backlog" while the completed story artifact is `done` (`spec-6-7-aot-and-trimming-posture-reference.md:5`) and sprint status also says `done` (`sprint-status.yaml:271`). **Disposition:** fix now as a proposed spec reconciliation after AGG-3 is settled. **Upstream lesson:** reconcile the planning status whenever later story work changes its recorded state.

**Architecture, duplication, and size checks.** The scoped 6.6 code preserves the Contracts → Client/DomainService → Server direction in its type and registration paths (`src/Hexalith.EventStore.Contracts/Events/EventPayloadVersionAttribute.cs`; `src/Hexalith.EventStore.Client/Events/EventPayloadEvolutionRegistry.cs`; `src/Hexalith.EventStore.Server/Events/EventPersister.cs`). The shared registry and `UpcastRequest` are reused rather than independently reimplemented across normal, reconciliation, and rebuild dispatch (`src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:156,474`). No new layering or duplicate-fold finding was established in the reviewed files. `AggregateActor.cs` is 6,734 lines but grew by only 12 net lines over the 6.6 baseline; the new registry is 386 lines. Neither measurement supports an *epic-induced* god-class finding. The 443-commit range has seven unmeasured merges and substantial unrelated work, so these clean observations are limited to the scoped code, not the full epic-wide graph.

### Diff-scope review: adversarial, edge cases, verification gaps

The `bmad-review` lenses examined the staged, 1,821-line code diff over 15 principal files. Findings below were checked against current source and tests. The full 443-commit diff was too interleaved with other epics for code-lens attribution; this is a narrowed review. Adversarial reports concerning direct publication or rehydration of malformed envelopes were dropped because the reviewed evidence did not establish an unvalidated production route to those methods (`EventPersister.cs:129-133`; `EventStreamReader.cs:149,169`; `AggregateActor.cs:1882,4626`).

**REV-1 — reconciliation and named rebuild lack upcast regression assertions.** The implementation upcasts before `ReconcileAsync` and `PrepareRebuildAsync` (`src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:156-171,474-495`), but their tests accept any `ProjectionRequest` and assert only status or batch keys (`tests/Hexalith.EventStore.DomainService.Tests/DomainProjectionDispatcherV2Tests.cs:328-353,402-449`). The versioned projection test covers ordinary dispatch (`tests/Hexalith.EventStore.DomainService.Tests/VersionedProjectionDispatchTests.cs:135-167`). Removing either upcast call could let a renamed V1 event reach a handler in its old shape without those tests failing. **Disposition:** fix now with captured-handler assertions for a registered rename and transformed JSON in both paths. **Upstream lesson:** each distinct projection entry point needs its own versioned event assertion.

**REV-2 — a pre-registered processor can bypass host registry injection.** `AddEventStoreClient<TProcessor>` uses `TryAddScoped` for the only factory that sets `IEventPayloadEvolutionAware.EvolutionRegistry` (`src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:129-139`). If a host registered `TProcessor` first, the factory is skipped and the resolved aggregate retains a null registry (`src/Hexalith.EventStore.Client/Aggregates/EventStoreAggregate.cs:29-32`); the existing registration tests cover only registration by EventStore itself (`tests/Hexalith.EventStore.Client.Tests/Registration/AddEventStoreTests.cs:169-234`). A separately registered upcaster can then be missed on replay. **Disposition:** fix now if pre-registration is supported; otherwise document and enforce the registration contract. **Upstream lesson:** DI ordering is a behavioral boundary and needs a targeted test.

**VER-1 — the broad secrets gate is still red.** The focused current-tree invocation of `SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` failed with 791 reported path/line matches (see Behavior verification; test assertion at `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.cs:32-44`). The earlier Story 6.6 owner exception cited 19 findings and the later execution record cited 152 (`spec-6-6-event-versioning-and-upcasting-implementation-3.md:386,419-424`); neither is proof that the current 791 findings are safe. The present matches include reusable agent-skill resources, so attribution to 6.6 is unproven. **Disposition:** fix now through separate security/CI triage. **Upstream lesson:** a scoped story exception must not silently become a general CI pass.

## Behavior verification

`dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Release --no-restore -m:1 -p:HexalithTenantsFromSource=true -p:NuGetAudit=false` passed with zero warnings and errors. The built xUnit v3 assembly's `VersionedWireRoundTripTests` passed 2/2. Its actor write/read test routes through JSON domain-service request/response, substituted actor state, a captured publisher call, stream rehydration, and a second domain-service replay (`tests/Hexalith.EventStore.Server.Tests/DomainServices/VersionedWireRoundTripTests.cs:28-133`). This tests the changed flow in process; it does not exercise a real Dapr state provider or broker.

The Contracts.Tests Release build passed with zero warnings and errors. `AotTrimmingPostureTests` passed 8/8, including seeded guard violations (`tests/Hexalith.EventStore.Contracts.Tests/Packaging/AotTrimmingPostureTests.cs:7-102`). A focused current-tree run of `SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` failed: expected zero, found 791 path/line findings, including repository agent-skill resources. This is a broad repository gate failure; the command did not establish that Story 6.6 introduced those matches (`tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.cs:32-44`). Its earlier Story 6.6 completion exception covered a different, smaller failure set (`spec-6-6-event-versioning-and-upcasting-implementation-3.md:419-424`). The flagged paths require separate triage.

`aspire doctor --non-interactive` passed its required checks (six passed, zero failed). `aspire start --non-interactive`, followed by `aspire wait eventstore`, `aspire wait sample`, and `aspire wait sample-api`, observed all three resources healthy. `aspire stop --non-interactive` shut the topology down. No live sample declares a versioned event/upcaster (`rg EventPayloadVersion|IEventPayloadUpcaster samples` returned no matches), so a live versioned command was not exercised. The in-process actor test and the untested live provider/broker boundary are kept separate in this verdict.

## Previous-retro follow-through

The most recent retained prior retrospective is Epic 3 (`epic-3-retro-2026-09-07.md`); no Epic 4 or 5 retro was found. Sprint status currently has 16 Epic 3 items that are not `done` (`sprint-status.yaml:534-654`). The exact IDs below are selectors for a future `--set-action-status` call. **No status transition is proposed**: the current status and targeted source searches do not establish completion of any item, and the rejected item is already explicitly disposed.

| Exact selector ID | Current evidence and follow-through |
| --- | --- |
| `epic-3-retro-item-24-make-deployed_runtime_parity-a-computed` | `open`; no verified computed-verdict closure. |
| `epic-3-retro-item-25-observe-the-running-container-rather-tha` | `open`; no verified running-container observation closure. |
| `epic-3-retro-item-26-bind-the-validating-codec-bytes-to-the-p` | `open`; no verified producer/validator codec binding closure. |
| `epic-3-retro-item-27-collapse-canonical_bytes-to-one-implemen` | `open`; multiple canonical-byte helpers remain (`tools/release_evidence_handlers/v3.py:98,553`); no verified closure. |
| `epic-3-retro-item-28-derive-the-assembler-s-repository-root-i` | `open`; no verified independent-root test closure. |
| `epic-3-retro-item-29-document-the-release_evidence_handlers-m` | `open`; `docs/ci.md` has no `release_evidence_handlers` explanation and its documentation test is conditional (`ContainerPublishingGovernanceTests.cs:994-999`). |
| `epic-3-retro-item-30-run-the-category-heavyweightcontainerpub` | `open`; CI still filters `Category=HeavyweightContainerPublish` (`.github/workflows/ci.yml:93`); no named alternate workflow was verified. |
| `epic-3-retro-item-31-decide-the-release-bypass-validation-que` | `open`; `bypass-validation` remains in `.github/workflows/release.yml:9,36` and `docs/ci.md:232-237`; no owner decision verified. |
| `epic-3-retro-item-32-restore-set-equality-for-the-test-projec` | `open`; no verified set-equality closure. |
| `epic-3-retro-item-33-correct-the-story-3-8-builds-pin-in-epic` | `open`; `epics.md:2574` still names `f75daebd`. |
| `epic-3-retro-item-34-repair-the-three-deferred-work-anchors-p` | `open`; no verified anchor repair. |
| `epic-3-retro-item-35-give-story-3-8-a-story-artifact-archive` | `open`; no verified Story 3.8 artifact/renumbering closure. |
| `epic-3-retro-item-36-require-the-story-key-in-commit-subjects` | `open`; no verified commit-subject enforcement. |
| `epic-3-retro-item-37-add-a-check-reconciling-the-epics-md-sto` | `open`; no epics/sprint story-set check was found in `tools/`, `scripts/`, or `tests/`. |
| `epic-3-retro-item-38-stop-binding-executable-guards-to-commen` | `rejected` in sprint status, with the superseding rationale already recorded there; leave unchanged. |
| `epic-3-retro-item-39-adopt-falsify-by-observation-as-the-bar` | `open`; no verified general guard criterion. |

The five explicitly searched code/doc cases above support leaving their statuses unchanged. For the remaining entries, “no verified closure” records limited follow-through, not proof that work never occurred. No prior-item status will be changed by this retrospective.

## Action items

All remediation and specification changes below are **proposed** for the normal owner workflow; this retrospective does not apply them.

| ID | Owner | Proposed action and source |
| --- | --- | --- |
| `epic-6-retro-item-1-complete-story-6-2` | EventStore runtime owner | Implement the approved folded snapshot contract, including bounded bytes and automatic/manual replay parity (AGG-1; `epics.md:4913-4974`). |
| `epic-6-retro-item-2-approve-story-6-3` | Projection architecture owner | Complete and approve the projection cost/sequence guard specification before 6.4 starts (AGG-1; `epics.md:4976-5044`). |
| `epic-6-retro-item-3-complete-story-6-4` | Projection runtime owner | After 6.3 approval, implement the current-head zero-read and bounded-tail projection contract with sequence guards (AGG-1; `epics.md:5046-5117`). |
| `epic-6-retro-item-4-reconcile-story-6-6-ac4` | EventStore architecture owner | Decide whether AC4's non-JSON startup check must be implemented or whether its governing criterion should be reconciled to the approved write-time refusal (AGG-2). |
| `epic-6-retro-item-5-reattest-aot-posture` | AOT posture owner | Review `docs/reference/aot-and-trimming-posture.md` at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` and record an explicit attestation for those bytes, or reopen 6.7 (AGG-3). |
| `epic-6-retro-item-6-reconcile-story-6-7-planning` | Epic planning owner | Correct the stale 6.7 backlog sentence after its acceptance state is resolved (AGG-4). |
| `epic-6-retro-item-7-test-projection-upcast-boundaries` | DomainService projection owner | Add named reconciliation and rebuild tests that capture a renamed V1 event after upcasting (REV-1). |
| `epic-6-retro-item-8-protect-pre-registered-processors` | Client SDK owner | Define the supported pre-registration order and prove host-registry injection or fail-fast behavior for a processor registered before `AddEventStoreClient` (REV-2). |
| `epic-6-retro-item-9-triage-secrets-gate` | Security/CI owner | Triage the current 791 secrets-scan matches by path and rule, correct the offending content or scanner as warranted, and rerun the blocking test without broadening the Story 6.6 exception (VER-1). |

## Acceptance verdict

**Machine verdict: `rejected` against declared criteria.** `detect-epic --epic 6` returned `story_count: 11` with `pending_stories: [6-2-folded-snapshot-implementation, 6-3-projection-delivery-cost-and-sequence-guard-spec, 6-4-projection-cost-and-sequence-guard-implementation]` (`sprint-status.yaml:255-272`). The epic explicitly requires 6.2, 6.4, and 6.6 runtime outcomes before delivered value may be claimed (`epics.md:4846`). Thus even a clean 6.6 implementation and passing focused checks could not accept this epic. AGG-2 and AGG-3 also leave declared acceptance evidence unresolved. The user authorized running this retrospective over unfinished stories, but gave no verdict override. The updater changed `epic-6-retrospective` from `optional` to `done`, appended nine open actions, and left all earlier action statuses unchanged. `done` records that this review ran; it does not mark the epic accepted.

## Open questions

- Will the EventStore architecture owner retain AC4's startup non-JSON check or ratify the documented write-time refusal as the governing 6.6 criterion (`epics.md:5263-5267`; Story 6.6 triage `:131`)?
- Does `AddEventStoreClient<TProcessor>` promise to work when `TProcessor` was pre-registered by the host (`EventStoreServiceCollectionExtensions.cs:129-139`)? The fix for REV-2 depends on that contract.
- Can the AOT posture owner attest the current `99395b0a…` page bytes after the post-review edits (`spec-6-7-aot-and-trimming-posture-reference.md:135-141`)?
