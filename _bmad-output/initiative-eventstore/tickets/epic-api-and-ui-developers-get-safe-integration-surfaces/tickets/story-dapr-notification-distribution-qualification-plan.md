---
title: Dapr Notification Distribution Qualification
type: feature
created: '2026-10-11'
status: done
route: dispatch
review_loop_iteration: 0
baseline_commit: f2b480b68a8bd5369b3cdf550340e0fadfb2332b
story_id: '2.13'
story_key: 2-13-dapr-notification-distribution-qualification
context:
- _bmad-output/initiative-eventstore/archive-v6/implementation/2-13-dapr-notification-distribution-qualification.md
- _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
- _bmad-output/implementation-artifacts/spec-evidence-storage-simplification.md
ticket: 13
v6_key: 2-13-dapr-notification-distribution-qualification
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The SignalR Redis backplane remains a provider dependency without an accepted exception. The Dapr callback proves local broadcast, not delivery to authorized clients on every replica.

**Approach:** Compare Dapr pub/sub fan-out and Azure SignalR output binding with Redis. Prove a design through two-host, two-sidecar projection delivery, then transition both host graphs and deployment assets together. If neither passes, record gaps and seek a scoped exception decision.

## Boundaries & Constraints

**Always:** Preserve Story 2.8's `ProjectionChanged` and additive `ProjectionChangedDetail`, authorized joins and rejoin, metadata bounds (16 entries; 2,048 serialized UTF-8 bytes), and Debug-only logging of values. Signals are hints; persisted projection evidence governs freshness and success. Bind identities, limits, review decisions, UTC tests, and rollback in an immutable packet. Follow AD-8/9/12/26 profile gates; Story 2.16 owns NFR5 primary evidence.

**Never:** Treat a single replica, mock, HTTP acceptance, or notification alone as proof. Assume competing consumers reach every hub or the binding supplies negotiation and membership. Add provider fallback, weaken authorization, expose credentials, forge `Current`, retire Redis before rollback proof, provision external service, or accept an exception without authority.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Scoped change | Persisted tenant A projection changes; A and B hosts each hold an authorized A client | Both clients receive signal and detail, then read back the same authoritative projection version; tenant B receives none | Missing replica delivery fails qualification |
| Reconnect or duplicate | Client reconnects/rejoins after auth change; repeated or reordered notice | Reauthorize group; re-query persisted state; no duplicate completion or domain mutation | Denied rejoin receives no tenant data |
| Outage | Sidecar, provider, host, or query unavailable | Bounded/cancellable failure, honest `Stale`, `Degraded`, `Unavailable`, or `Unknown`; restore re-queries | No silent fallback or unbounded retry |
| Denial | Anonymous, wrong/conflicting tenant, forged group, expired identity | Reject before group join or downstream work on both hosts | Safe reason code, no private group/payload disclosure |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/SignalRHub/SignalRServiceCollectionExtensions.cs`, `SignalROptions.cs` — `ConfigureBackplane` chooses Redis; Gateway compiles linked source.
- `src/Hexalith.EventStore/SignalRHub/ProjectionChangedHub.cs`, `IProjectionChangedClient.cs`, `SignalRProjectionChangedBroadcaster.cs` — groups and signal/detail wire contract.
- `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs`, `DaprProjectionChangeNotifier.cs` — signed Dapr callback and local broadcast; preserve provenance.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` — client/negative-control patterns; no sidecars or persisted change. `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/Oq8PostgresqlFixture.cs` — two-process sidecar blueprint; shadow host is not proof.
- `src/Hexalith.EventStore.AppHost/Program.cs`, `src/Hexalith.EventStore.AppHost/DaprComponents/pubsub.yaml`, `deploy/dapr/subscription-projection-changed.yaml` — one-host profile and subscription assets.
- `src/Hexalith.EventStore/Hexalith.EventStore.csproj`, `src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj` — both carry the Redis package. `docs/architecture/dapr-infrastructure-exceptions.yaml` holds the register; `docs/concepts/dapr-infrastructure-boundary.md`, `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` (AD-34 current state, freshness signals, open-issues row) and `prd.md` §8.4 state the disposition.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/implementation-artifacts/evidence/story-2-13/qualification.md` — compare exact Redis, Dapr pub/sub and `bindings.azure.signalr` profiles across negotiation, targeting, fan-out, ordering, recovery, auth, credentials, cost, and rollback; mark unsupported/unrun rows. (Removed under AD-12; summarized in the story's Disposition.)
- [x] `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionRuntimeProofTests.cs`, `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionFixture.cs` — run two hosts with independent sidecars, shared app identity, per-host clients, projection trigger/readback, signal/detail bounds, and reconnect/duplicate/outage/denial cases. Final run at `c5d1c280d`: 112 passed, 1 failed (full-class sidecar readiness); recorded in the story.
- [x] `src/Hexalith.EventStore/SignalRHub/SignalRServiceCollectionExtensions.cs`, `SignalROptions.cs`, both host `.csproj` files, `src/Hexalith.EventStore.AppHost/Program.cs`, `src/Hexalith.EventStore.AppHost/DaprComponents/pubsub.yaml`, and `deploy/dapr/subscription-projection-changed.yaml` — not applicable: no candidate and profile passed, so nothing changes. These files stay as they are under the accepted exception.
- [x] `docs/concepts/dapr-infrastructure-boundary.md`, `docs/architecture/dapr-infrastructure-exceptions.yaml`, `_bmad-output/initiative-eventstore/archive-v6/implementation/2-13-dapr-notification-distribution-qualification.md`, `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml` — record the owner-accepted exception (2026-10-25, single-maintainer-attested) and the 3.17 handoff; story and sprint row `done`.

**Acceptance Criteria:**
- Given both candidates and Redis, when Architecture/Security/Test review the matrix, then every operation has exact-profile evidence or a named gap, alternative, and owner.
- Given two hosts with independent sidecars and authorized clients, when a projection changes, then both hosts' relevant clients receive scoped signals, Dapr readback proves the persisted version, and denied clients receive none.
- Given reconnect, duplicate, outage, and rollback scenarios, when they run under the chosen profile, then bounded failure and honest freshness survive and the prior compatible path can be restored.
- Given completion is requested, when reviewers inspect the packet, then it binds identities, commands, results, UTC interval, scenarios, limits, and an approved disposition.

## Implementation Notes

### Owner disposition — 2026-10-25 (supersedes every continuation note)

The owner chose the frozen intent's exception branch: "If neither passes, record gaps and seek a scoped exception decision." No Dapr candidate passed on an installable runtime and production profile, and the owner accepted a scoped exception for the opt-in Redis backplane. The project has one maintainer, so the decision is labelled `single-maintainer-attested`. The three blocking gaps were tenant-topic enrollment, reused-endpoint restart on stock daprd, and no AD-26 production profile.

This change is documentation and tracking only:

- Move `signalr-replica-distribution` into `accepted_exceptions`. Record its exact paths, package, configuration keys, alternatives, the grants it withholds and a removal trigger.
- Update the boundary guide, the architecture/PRD status sentences and the story's Disposition.
- Mark the sprint row `done`.

No source, test, project, AppHost or deployment file changes. The final run at `c5d1c280d` is the evidence. The only new run is the transport-independent hub and backplane-wiring unit tests on that build: 39 passed. The exception grants no production eligibility, because AD-26 still decides the replica posture.

The dated continuation notes from October 19–25 are superseded. They are in Git history at `c5d1c280d8c1c1a207cd159d817f614e93c93130`.

## Spec Change Log

- 2026-10-25 — Owner decision: accept a scoped exception for the opt-in SignalR Redis backplane instead of another local requalification run. The tasks were rewritten to the exception branch and the stale continuation notes were replaced. Frozen intent is unchanged.
- 2026-10-25 — Replaced the deleted frontmatter report with the approved evidence-storage
  policy and documented its read-only historical retrieval. New unchanged-runtime
  qualification results belong in the original story's Verification section under
  AD-12. Prior failures and all production/disposition gates remain open.

The [shared-channel concurrency evaluation](evidence/story-2-13/qualification-2026-10-21-concurrency-retirement.md)
reproduces eviction cancelling held actor/reminder/stream RPC attempts and rejects
a reset alternative after a pinned grpc-go resolver-churn data race/fatal error.
A second disposable runtime uses pool retirement and final-lease closure; focused
race/context controls, reused-endpoint recovery, the complete six-case class,
post-class Go/churn checks, 66 focused application checks and Redis pass. Initial
watcher startup failures remain retained beside a measured external ceiling drop.
Real projection composition and ordinary Direct projection fail and remain
unresolved; this is not overall qualification. Historical packets, original
runtime/source subjects, production graphs, frozen intent and accepted-exception
register remain preserved. The active spec/sprint stay in-progress and original
story backlog; launch-identity hardening and all production/disposition gates
remain deferred/gated. No staging, commit or push was performed by this task.


The [October 21 isolated runtime evaluation](evidence/story-2-13/qualification-2026-10-21-runtime-recovery.md)
retains a deterministic pooled-backoff red/green regression and a disposable,
explicitly selected Dapr candidate. Three final-binary reused-endpoint traces
observe eviction, the unchanged built-in retry, restored actor persistence and
broadcast in about one second. The final distribution class passes all six
cases; upstream router/manager controls, the Debug graph, 66 focused checks,
real projection composition, Direct and retained Redis regressions pass on their
recorded identities. An externally observed inotify ceiling drop and all startup
failures remain retained; original-ceiling restoration remains blocked by
unrelated watch use. The installed runtime, production graphs, historical packets,
frozen baseline, original backlog story and accepted-exception register stay
unchanged. Local evaluation advances no whole-story checkbox or completion/review
status; production qualification, rollback and authorized disposition remain gated.


The [October 21 restart routing continuation](evidence/story-2-13/qualification-2026-10-21-restart-trace.md)
reproduces the surviving host's failed remote ETag invocation after restart.
Both controlled reused-endpoint failures retain successful independent TCP
connects during the unchanged 15-second signal wait; the additive fresh internal
endpoint profile passes twice with initial second-host actor ownership proved.
Pinned runtime/pool/backoff sources support retained gRPC reconnect state, with
no direct channel-state capture or runtime repair claimed. The final full class
records 5 passed and 1 failed of 6, and the Debug graph plus 66 focused existing
checks pass. Same-endpoint recovery and all production/disposition gates remain
open; this continuation advances no whole-story checkbox or completion status.

- 2026-10-20 — The user resolved the metadata accounting conflict: "Enforce the serialized-byte limit in the approved story spec." The frozen intent is unchanged. Compact default System.Text.Json metadata sizing now includes punctuation and escaping across producer, receiver and broadcaster, with Contracts-owned ceilings. The [October 20 continuation](evidence/story-2-13/qualification-2026-10-20.md) separates the observed pre-fix gap from final-source qualification and replica restart evidence. Profile/owner gates and the retained Redis disposition remain unresolved.
- 2026-10-20 — The user clarified: "production is on local 192.168.1.30 kubernetes server. Azure or AWS is not MVP." This narrows the target; it approves no issuer, broker, runtime upgrade, cluster mutation, or production transition. The frozen intent and required candidate comparison are unchanged.

## Review Triage Log

Review scope is the authorized local reused-endpoint continuation from run-start
`bbfd0fada14ce11e137365637238af4fec2f7f7f`; the frozen story baseline is preserved.
The original runtime packet/report remain immutable. Review does not advance status
or production authority. Follow-up evidence belongs in a separate review supplement.

| Finding | Verdict | Evidence and route |
| --- | --- | --- |
| Blind 1: whitespace selector falls back | low | Whitespace/empty selection deliberately uses the installed default. The report's invalid-selection wording can be read more broadly; clarify this interface in the supplement, without changing tested fixture behavior. |
| Blind 2: healthy-server Unavailable evicts | medium | The patch deliberately classifies by status, not connection state; a server-originated Unavailable also evicts. This wider behavior remains a runtime qualification gate. Reject a wider recovery redesign in this local experiment; no installed/production runtime is changed. |
| Blind 3: shared-channel concurrent users | medium | Pool destruction closes the channel and can interrupt concurrent users. The original report explicitly retains this unqualified risk. Broader runtime/concurrency qualification and production selection remain gated by the user's intent; no production safety claim or exception is supplied. |
| Blind 4: incomplete extracted-tree identity | medium | Build receipts bind the archive, router and manifests, rather than every extracted file. Add a complete read-only post-build tree comparison to the supplement; it cannot retroactively supply a pre-build observation. |
| Blind 5: timeline correlation | false | Each of the three retained measured windows has exactly one first-controller actor invocation and one retry error naming the selected reused endpoint, followed by recovery and the matching request completion. No competing invocation is present in these captures. Wider concurrent profiles remain unqualified. |
| Blind 6: handoff not checked by verifier | medium | The original verifier checks indexed packet bytes but does not compare external handoff documents. Add explicit successor handoff checks while preserving the original handoff and its spec snapshot. |
| Blind 7: candidate provenance cross-checks | medium | Equal host hashes alone do not mechanically compare final scenario/build/patch/runtime records. Add those comparisons in the separate review verifier. |
| Blind 8: optional final artifacts | medium | Removing the original index/timelines skips their guarded checks. Require final artifacts in the successor verifier and validate the final class independently. |
| Blind 9: optimized Python removes assertions | medium | PYTHONOPTIMIZE can suppress original assertions. The successor verifier must explicitly reject optimized execution and run the original verifier with optimization disabled. |
| Edge 1: closing active shared users | medium | Same demonstrated close semantics and gated limitation as Blind 3. Reject a pool-retirement redesign in this scoped local continuation; concurrent production behavior remains unqualified. |
| Edge 2: executable hash/start race | maybe-false | No executable mutation occurred in retained before/after observations, but they do not exclude a change-and-restore race. A concurrent mutation experiment or atomic launch/image-identity mechanism would settle this unverified medium risk; defer that fixture hardening. |
| Edge 3: recorder spawn error | low | OSError would bypass the receipt writer for an absent executable, but all 28 recorded commands actually spawned. Reject added generic recorder recovery complexity for this immutable one-off packet. |
| Edge 4: recorder command hang | low | The recorder has no global watchdog, but no command hung; scenario and call budgets remain tested. Reject new generic process-tree timeout/cleanup machinery in this continuation. |
| Verification 1: cancellation predicate survives mutation | medium | A temporary overlay proves existing controls pass with the ctx.Err guard removed. The new deterministic cancelled-Unavailable control passes the candidate and rejects that mutation. Retain its exact source, commands and logs in the separate supplement; no runtime or application code changes. |


### Shared-channel continuation review — 2026-10-21

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| B1 | medium | patch | Draft verifier requests missing receipt names. Preserve the draft; canonical integrity checks and a separate qualification gate will use actual filenames. Failed regressions must still fail qualification. |
| B2 | medium | patch | Final closing bindings were pending during review; finish inventory, spec snapshot and preservation checks before closure. |
| B3 | medium | patch | Old recorders omit effective Go overlays before/after execution. Preserve old receipts and rerun final Go checks using complete overlay capture on unchanged product source. |
| B4 | medium | defer | Some regression source snapshots omit application fixtures/configuration. Application binaries are hash-bound, but that is not full source provenance. Retain a retrospective observation and require fuller future qualification inputs; do not claim pre-run capture. |
| B5 | medium | patch | Retained recorders use assertions for immutability. Actual runs used ordinary Python and no overwrite is observed. Preserve old tools and use unconditional exclusive creation for new records. |
| B6 | medium | patch | Existing concurrency barrier starts after retirement. Add an initially-active retirement/acquisition/final-release race control via overlay. |
| B7 | medium | patch | Post-retirement cancellation/deadline cases were absent. Add live caller controls and verify replacement-channel users stay healthy. |
| B8 | medium | patch | Counter-only Close cannot prove pool lock availability. Add a blocking Close control and simultaneous acquisition. |
| B9 | medium | patch | Manifest-only PID discovery misses failed starts. Supplement with an independent workspace product-path scan; retain launch-identity deferral. |
| B10 | medium | patch | Timeline helper permits empty persistence lists. Actual four lists are nonempty; canonical checks must reparse actor-correlated events and require persistence before broadcast. |
| E1 | medium | patch | Duplicate B1: missing filenames are real. The two projection failures must remain failures and qualification incomplete. |
| E2 | low | patch | Abandoned first-candidate finalizer targets an uncreated report. Preserve and explicitly retire it; use the closing directory instead. |
| G1 | medium | patch | Pre-verified gap: extra-release router mutant passes old controls. Retain/rerun the second-lease control and mutant with complete identities. |
| G2 | medium | patch | Duplicate B1/E1: planned checker cannot read actual receipt names. Its all-pass qualification gate remains unsatisfied; no waiver. |


Review follow-up retains passing additional lifetime controls and a full Go race replay with complete overlay identities in `evidence/story-2-13/concurrency-closing-2026-10-21/review-lifetime-controls/`. The caller-lease mutant is rejected, persistence is checked against raw actor-correlated logs, and retired tooling is documented separately. B4 remains deferred: retrospective application fixture snapshots cannot provide pre-run provenance. The canonical qualification gate remains failed for both projection regressions; no status or authority advances.


Closing audit: the Redis test body passes, but its receipt records nine assembly/deps before/after differences, so stable-binary compatibility remains unqualified. Later workspace output drift is separately retained; its writer is unattributed and current user outputs are preserved. The final qualification gate fails for the two projection regressions and this identity ambiguity. Complete raw-log, overlay and historical preservation checks do not grant qualification or approval.

### October 25 unchanged local continuation review

Review covers this continuation's documentation changes against run-start
`749767072b8c2ea2abc8a23540ca65471d078c49`; the frozen story baseline is preserved.
The edge-case and verification-gap reviewers found no additional issues. This is
a local documentation review, not a whole-story qualification or owner approval.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| October 25 Blind 1: fallback output provenance | medium | patch | Added nine captured assembly/deps identities, build/reuse provenance and the earlier pair's missing deps/sample capture. The story now distinguishes execution stability from complete source correspondence. |
| October 25 Blind 2: disposable runtime reconstruction | medium | patch | Added the upstream revision and six historical Git retrieval references for the patch, dependencies, toolchain and build command. Missing current inputs and the inability to reproduce the runtime are explicit. |
| October 25 Blind 3: auxiliary topology commands | medium | patch | Added the exact start, readiness and resource-stop sequence, process/resource names, and the retained in-run state observation. Missing separate wait/stop receipts are explicit. |
| October 25 Blind 4: support service identities | medium | patch | Added Redis, placement, scheduler and Aspire CLI identities. The story labels their inspection as retrospective and states that absent pre-run captures cannot be supplied retroactively. |

### October 25 current-workspace requalification review

Review covers the new Verification section in the original story, measured against
run-start `aa46e2526ab33b2f4b220478c8acc097f7ad01b0` and its recorded checkouts.
The frozen baseline and all prior findings remain unchanged. The edge-case and
verification-gap reviewers found no additional issues. This local documentation
review advances no whole-story status, production qualification or approval.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| Current-workspace Blind 1: logical readback observations omitted | medium | patch | The real-projection manifest retains both counts, equal ETags, host/sidecar PIDs, connection ownership and tenant-denial results. Added a compact summary to the story so logical readback remains assessable after temporary output expires. |
| Current-workspace Blind 2: generated component identities omitted | medium | patch | Component kinds alone do not bind tested configuration bytes. Added the real-projection manifest's pub/sub, state-store and subscription hashes, explicitly limited to that scenario. |
| Current-workspace Blind 3: focused test runner hashes omitted | low | patch | The 102-test command uses a separate executable. Added its DLL and dependency-manifest hashes from matching before/after entries in `focused-server.json`. |
| Current-workspace Blind 4: Redis command template differs | low | patch | The generated Redis report contains a static `dotnet test` template. Clarified that it was not executed and that the captured direct executable invocation is authoritative; retained report bytes remain unchanged. |

All four corrections are documentation additions sourced from existing receipts;
no runtime tests were repeated. The production/disposition gates and missing Go
requalification remain open. Review logging is the only change to this spec.

### October 25 current-revision continuation review

Review covers only this run's Verification append in the original story. Results
remain bound to `340b1d1a9f5f259d70ade0aa88e969d5a5e855c5`; concurrent commit
`245ded36b78b960b57728f845f9a8aae62275908` is outside the tested revision and
reviewed change. The frozen baseline, statuses and whole-story gates are preserved.
The edge-case and verification-gap reviewers found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| Current-revision Blind 1: sequential-command claim | low | patch | The in-distribution support-state receipt records read-only inspection during the distribution test. Limit sequencing to the build and five test commands and identify the concurrent observations. |
| Current-revision Blind 2: reused-endpoint observations omitted | medium | patch | Both restart manifests prove initial second-host actor ownership, unchanged internal ports and persisted version/ETag 1 to 2. Retain these observations beside the pass counts so recovery evidence survives temporary output expiry. |
| Current-revision Blind 3: fault-effect and cancellation observations omitted | medium | patch | The reset and blackhole manifests retain actual disconnect/reconnect/discard counters, bounded cancelled reads and restored/final persisted versions. Add their compact measurements and preserve the synthetic-state/freshness limits. |
| Current-revision Blind 4: tenant-denial observation window omitted | low | patch | The real-projection proof checks four other-tenant channels concurrently using one-second reads. State that bound beside the negative delivery flags. |

These are documentation corrections using existing measurements; they require no
runtime rerun and confer no production qualification or approval. Review logging
is the only change to this spec.

### October 25 d41a3c55 continuation review

Review covers this run's Verification append in the original story against
`d41a3c55a684491d02f61c5ea98e0f74332b5d4d`. The frozen baseline, statuses and
whole-story gates remain unchanged. The edge-case and verification-gap reviewers
found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| d41a3c55 Blind 1: environment missing from copyable commands | low | patch | The temporary recorder sets all four variables for every command; only the proof fixture consumes the candidate selector. Add explicit exports and correct the integration-only wording so a copied invocation preserves the measured settings. |
| d41a3c55 Blind 2: restart process identities compressed | medium | patch | Both restart manifests retain original and replacement host/sidecar PIDs plus unchanged internal gRPC ports. A labeled table makes the replacement and focused/full-class distinction assessable without temporary captures. |
| d41a3c55 Blind 3: projection log correlation omitted | low | patch | The real-projection manifest binds synthetic tenant, topic, aggregate and correlation values to the reported connections and readback. Record those test-generated identifiers while retaining the shared-topology limitation. |
| d41a3c55 Blind 4: metadata boundary results omitted | medium | patch | Both restart captures record 2,048 serialized bytes accepted on both hosts and 2,129/2,050/2,060-byte vectors rejected. State those measured outcomes beside the unchanged contract limits. |

These corrections use existing command receipts and scenario captures. No runtime
tests were repeated for documentation edits. Review logging is the only change to
this spec; local passes supply no CI result, production qualification or approval.

### October 25 7012502b continuation review

Review covers only this continuation's Verification append in the original story,
against run-start `7012502bc094484eb2d4687badb98cb3b5e52b73`. Concurrent
payload-protection changes are outside this review. The frozen baseline, intent,
statuses and whole-story gates remain unchanged. The edge-case and verification-gap
reviewers found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| 7012502b Blind 1: drift chronology | low | patch | The build's after-status already records the concurrent owner-delivery spec edit, outside the measured source inventory. Corrected its chronology separately from the later payload-protection source edits. |
| 7012502b Blind 2: focused readback identity | medium | patch | Added the focused restart manifest's exact scenario and logical read-model key beside version/ETag 1 to 2, preserving the synthetic-state limitation. |
| 7012502b Blind 3: copied-output replay | medium | patch | Added receipt-backed preparation/comparison replay steps, without another measured execution or source-correspondence claim. Parent verification confirmed all 682 copied file identities and the recorded zero exit. |
| 7012502b Blind 4: lifecycle command sequence | low | patch | Added the existing receipts' ordered sample waits, both failed stops and recovery commands/results without rerunning the topology. |
| 7012502b Parent 1: cleanup wording | low | patch | Limited cleanup claims to this continuation's actions and preserved the observed unrelated process start times. |

These are documentation corrections from existing measurements. The six-case
distribution run remains identity-ambiguous, the copied 102-control result remains
a separately identified output subject, and the unrun regressions and earlier Go
failures remain open. No production qualification, approval or status advancement
is supplied.

Final parent checks passed the tracked-file policy (9,050 entries), whitespace,
copied-output inventory, frozen-intent preservation, unchanged sprint status and
append-only story history. Concurrent HEAD
`fd083a91b67a3bca10016f1f645da913c7ef526e` was observed afterward; it is outside
the tested revision and this continuation's reviewed changes. No runtime tests
were repeated for documentation corrections.

### October 25 6ca1b4cb continuation review

Review covers only this continuation's Verification append in the original story,
against run-start `6ca1b4cb9d422017138541036b3c23397265de98`. The frozen baseline,
intent, statuses and whole-story gates remain unchanged. Edge-case and
verification-gap reviewers found no additional issues. Command counts, timestamps,
output hashes and failure descriptions matched the local receipts.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| 6ca1b4cb Blind 1: outage publication outcomes omitted | medium | patch | Reset and blackhole manifests retain `DaprException` after 70.4399 ms and cancellation after 1,999.8448 ms, respectively. Add these measurements beside read cancellation bounds so publication failure can be assessed independently. |
| 6ca1b4cb Blind 2: catalog restart requirement compressed | low | patch | `ReloadSidecarsAsync` stops both sidecars and then starts both. Name that sequence explicitly rather than implying live subscription refresh. |
| 6ca1b4cb Blind 3: fresh-endpoint comparison identities omitted | low | patch | The fresh-endpoint manifest records original host/sidecar PIDs 63452/63565, replacements 64827/80045 and internal port 34867 to 44529. Retain them beside the reused-endpoint rows without claiming that comparison resolves reused-endpoint failures. |
| 6ca1b4cb Blind 4: client dependency versions omitted | medium | patch | The integration dependency manifest's recorded hash still matches current bytes and names Dapr.Client 1.18.10 and Microsoft.AspNetCore.SignalR.Client 10.0.13. Add those exercised client identities without claiming complete dependency coherence. |
| 6ca1b4cb Blind 5: final documentation check results implicit | low | patch | The implementation handoff reports both post-append checks passed. State those outcomes explicitly and run the narrow policy/whitespace checks again after review corrections. |

These corrections use existing receipts and source; no runtime rerun or behavioral
change is required. The stable real-projection failures, both Redis failures and
all historical/production gates remain open. This local documentation review
advances no completion/review status or approval. Final parent policy checks
passed (9,091 tracked entries), as did `git diff --check`. Parent preservation
checks confirmed the original story prefix, frozen intent, spec baseline/status,
sprint row and exception register; run-start HEAD remained unchanged.

### October 25 dee84974 continuation review

Review covers only this continuation's Verification append in the original story,
against run-start `dee8497458bfc92e094ac66fb977b2eddabd6c93`. The frozen baseline,
intent, statuses and whole-story gates remain unchanged. Edge-case and
verification-gap reviewers found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| dee84974 Blind 1: shared-endpoint topology understated | medium | patch | The in-distribution process receipt includes six additional auxiliary app identities on placement/scheduler endpoints 50005/50006. Corrected the participant list; bounded observations still establish no exclusive topology. |
| dee84974 Blind 2: scenario capture mapping omitted | low | patch | Nine manifests exist, including two reused-endpoint runs and catalog before/after captures. Added their exact temporary relative paths beside the measurements. |
| dee84974 Blind 3: Redis comparison observations omitted | medium | patch | The existing report records distinct origin/target PIDs, 21 ms signal delivery, the disabled-backplane control and a 5,747.1851 ms fail-open diagnostic. Added those observations with transport-only and source-drift limits. |
| dee84974 Blind 4: denial coverage summary imprecise | low | patch | Passing source includes malformed-tenant and replacement-identity denied-rejoin assertions. Enumerated exercised denials and distinguished the unestablished conflicting-claim and in-place revocation cases; no missing test is claimed fixed. |
| dee84974 Blind 5: inherited Contracts blocker unidentified | low | patch | Read-only historical retrieval identifies the Release command, 2,348 passes/1 failure/2 skips and 10,898 package-authority errors in retained MSBuild evidence. Added that identity without asserting a current Contracts failure or rerun. |

These corrections use existing receipts and test source; no runtime tests were
repeated. Parent checks independently confirmed all 550 measured output identities
match across all ten test boundaries. Concurrent commit
`8fb04342d487e8ec1df80a15a75f967227201294` was observed after the measured commands;
it is outside the tested revision and this continuation's reviewed changes.
Review logging is the only change to this spec. Local passes supply no CI result,
historical failure resolution, production qualification or approval.

### October 25 2696cf21 continuation review

Review covers this continuation's Verification append in the original story,
against run-start `2696cf21b3ed243f75c74feab5b947697e876d74`. The five test
commands ran at `12784fde729a4756564ae388fb6c2217c7323446`; this does not
establish build/source correspondence to that revision. Frozen intent, baseline,
statuses and whole-story gates remain unchanged. Edge-case and verification-gap
reviewers found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| 2696cf21 Blind 1: Platform cohort identity | medium | patch | Build receipts name `c4fad9cd10491547a2b3e94c108442eff38a6edd`; every test receipt names `5fa798f7d860a021feb8cccc35331271e3c9c802`. Distinguished these cohorts in the story. |
| 2696cf21 Blind 2: build-to-test source drift | medium | patch | Comparing build-after with first-test-before finds 13 changed source files and unchanged outputs. Recorded that boundary and denied correspondence of the reused binaries to the later source revision. |
| 2696cf21 Blind 3: auxiliary host exit omitted | low | patch | Both support describes report EventStore Finished with exit 134 and its sidecar exit 0. Retained those codes without inferring their cause from successful stop commands. |
| 2696cf21 Blind 4: process scan coverage | low | patch | The temporary observer matches EventStore paths and Dapr, excluding Tenants application hosts. Narrowed the absence claim to the inspected process families. |
| 2696cf21 Blind 5: catalog outcomes omitted | low | patch | Before/after manifests retain absent new-tenant delivery, two added exact subscriptions, unchanged host identities and both readbacks at version/ETag 2. Added these observations to the story. |

These are documentation corrections from existing receipts and source, requiring
no runtime rerun or behavioral change. Stable test-boundary identities do not
resolve build-to-test drift, historical failures or production/disposition gates.
All five corrections were checked against existing receipts; no new finding was
deferred. Final parent policy checks passed (9,096 tracked entries), as did
`git diff --check`. The original story prefix, frozen intent, spec baseline/status,
sprint file and exception register were preserved.

### October 25 c5d1c280 continuation review

Review covers this continuation's Verification append in the original story at
`c5d1c280d8c1c1a207cd159d817f614e93c93130`. The frozen historical baseline,
intent, statuses and whole-story gates remain unchanged. Edge-case and
verification-gap reviewers found no additional issues.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| c5d1c280 Blind 1: timeout wording | low | patch | The full-distribution log contains `TimeoutException`; clarify that no timeout budget was increased, preserving the failed execution. |
| c5d1c280 Blind 2: executable inventory scope | low | patch | The recorder hashes selected daprd, installed daprd and Aspire CLI only. Name those executables rather than implying Dapr CLI or .NET installation hash coverage. |
| c5d1c280 Blind 3: negative-delivery observation bounds | low | patch | Outage denials use four concurrent one-second reads. Catalog denials use two concurrent one-second detail reads followed by two concurrent one-second signal observations. State those limits beside the results. |
| c5d1c280 Blind 4: catalog topic/hash correspondence | low | patch | The after-rollout manifest binds both subscription hashes to exact added/fresh topic names. Include those names and its relative locator for traceability. |

These documentation corrections use existing receipts and test source. No runtime
tests are repeated. Parent comparison independently confirms all 17,613 measured
source/configuration entries and 550 outputs match the post-build snapshot across
all twelve test boundaries. The full distribution class remains 5 passed / 1
failed despite the passing focused catalog recheck; no cause, correction,
production qualification or completion is inferred. Review logging is the only
change to this spec.

### October 25 owner-disposition review

This review covers the exception disposition in the working tree against `c5d1c280d8c1c1a207cd159d817f614e93c93130`. That is narrower than the frozen baseline, matching the scope of earlier continuation reviews. The earlier subsections describe their own runs and predate this disposition. No intent_gap or bad_spec entry arose, so every surviving entry was patched or deferred.

| Finding | Verdict | Route | Evidence / action |
| --- | --- | --- | --- |
| Verification other 1: sprint row not `done` | low | patch | `sprint-status.yaml:92` still read `in-progress` with stale comments. Comments replaced; the status is synced to `done` in the finalize step. |
| Verification other 2: allowed paths omit key readers | medium | patch | `SignalRRuntimeProofEndpoints.cs:113-120` reads both keys; `ValidateSignalROptions.cs` and `SignalRRuntimeProofIdentity.cs` handle the option. Added all three to `allowed_paths`; corrected the story and architecture wording. |
| Edge 1: same allowed-paths gap | medium | patch | Duplicate of Verification other 2. |
| Edge 2: no exact package or Redis version | medium | patch | The PRD §8.4 exact-version rule applies. Added package `10.0.13`, its Builds pin path and the tested Redis `6.2.21`. |
| Edge 3: Redis outage fail-open not recorded | low | patch | `SignalRServiceCollectionExtensions.cs:52` sets `AbortOnConnectFail = false`; the final run measured HTTP 200 with `FailOpenFailure`. Added `outage_behavior`. |
| Edge 4: earlier Redis proof failures undisclosed | low | patch | The 6ca1b4cb run recorded two readiness-cancellation failures. Disclosed in the Disposition. |
| Edge 5: gaps unowned after `done` | medium | patch | AC4/AC5 partials and harness flakes had no ledger entry. Added one consolidated `deferred-work.md` entry. |
| Edge 6: trigger needs all conditions | low | patch | Now review on any change, remove only when all hold. |
| Edge 7: other docs still say unresolved | medium | patch | Updated `architecture-overview.md` (3 lines), `epics.md:335` and the Story 3.17 AC and task text. |
| Edge 8: acceptance is retroactive under AD-34 | medium | patch | AD-34 requires a decision before introduction; Redis already shipped. Added `retroactive: true` with a note. |
| Edge 9: `1.18.x` generalization | low | patch | Only stock `1.18.7` was tested. Wording corrected in the register and story. |
| Edge 10: env-only key untested | false | reject | `SignalRServiceCollectionExtensions.cs:46-47` falls back to `EVENTSTORE_SIGNALR_REDIS` when the option is null, so no bad outcome occurs. |
| Edge 11: removed runtime/topology requalification clause | medium | patch | Restored package-version, Redis-major and replica-topology changes as review triggers. |
| Edge 12: sprint row | low | patch | Duplicate of Verification other 1. |
| Edge 13: architecture open-issues row says register empty | medium | patch | Row at `architecture.md:566` updated. |
| Edge 14: retained path's outage behavior implied qualified | medium | patch | Same root cause as Edge 3; the AC4 row now states that the Redis path fails open. |
| Edge 15: Azure binding never run | low | patch | Records that it was not run and was excluded by the owner's 2026-10-20 scope decision. |
| Blind 1: tracker statuses disagree | low | patch | Duplicate of Verification other 1. |
| Blind 2: architecture contradictions | medium | patch | Open-issues row fixed; "This rule itself accepts no exception". |
| Blind 3: stale docs and story handoff | medium | patch | Same as Edge 7, plus the story's Verification Handoff rewritten to the current state. |
| Blind 4: allowed paths and "listed above" wording | medium | patch | Same as Verification other 2. |
| Blind 5: operator guides present production backplane | medium | defer | The 2026-05-03 guides already contradicted AD-26, so this is pre-existing; logged in `deferred-work.md`. The register now says `channelPrefix` sharing grants nothing extra. |
| Blind 6: acceptance table overclaims | medium | patch | AC2 notes no Dapr design was selected; AC3 notes the patched-runtime dependency; added the 5/1 class result and the catalog-test recheck. |
| Blind 7: gaps unowned | medium | patch | Duplicate of Edge 5. |
| Blind 8: restart-gap evidence missing from record | medium | patch | Added the `bbfd0fada` restart-trace pointer (verified present), the `1.18.7` scope and the patched-sidecar note. |
| Blind 9: actor defect beyond SignalR | medium | defer | Pre-existing runtime defect; the deferred entry now routes it to AD-26 and the open-issues table. |
| Blind 10: trigger, purpose, single-replica rationale | medium | patch | Added `purpose` and named the probe test in the trigger. |
| Blind 11: credential boundary, versions, status | medium | patch | Added `credential_boundary` and versions. The top-level `status` stays Story 3.17's schema field. |
| Blind 12: stock-runtime probe left undecided | low | patch | The handoff and trigger name it as the probe and state the environment requirement. |
| Blind 13: older subsection contradicted by this diff | low | reject | The fix edits this build's spec; this subsection records the disposition. |
| Blind 14: counts and dates | low | patch / reject | Story run date added. The spec count wording and command results are rejected as spec edits; results are logged below. |
| Blind 15: history-rewrite fragility and wording | medium | patch | The deferred entry now describes the daprd patch and says to report it upstream before the rewrite; "nine runs" and "preceding" wording corrected. |

After patching, the register parsed, `bash scripts/check-committed-files.sh` passed, and `git diff --check` passed.

## Verification

The final runtime results, commands, counts and UTC intervals at `c5d1c280d8c1c1a207cd159d817f614e93c93130` are in the [story's Verification section](../../../archive-v6/implementation/2-13-dapr-notification-distribution-qualification.md#verification--october-25-c5d1c280-continuation). No CI run is linked. This disposition changes documentation only.

**Commands:**
- `python3 -c "import yaml; yaml.safe_load(open('docs/architecture/dapr-infrastructure-exceptions.yaml'))"` — the register parses.
- `bash scripts/check-committed-files.sh` — the committed-files guard passes.
- `git diff --check` — no whitespace errors.
- `tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests -class '*ProjectionChangedHubTests' -class '*SignalRBackplaneWiringTests' -class '*SignalRHubEndpointTests'` — 39 passed, 0 failed (2026-10-25 17:36:20–17:36:22 UTC).


## Migrated epic acceptance criteria

**Given** the current self-hosted topology and Dapr pub/sub local-hub fan-out / Azure SignalR output-binding candidates
**When** exact-profile operation/guarantee comparisons are retained
**Then** negotiation, authenticated group membership, delivery to every relevant replica, scaling, ordering, duplicates, outage, credentials and tenant authorization are supported, gap-evidenced or unresolved
**And** competing-consumer delivery to one replica or binding/component existence cannot establish equivalence.

**Given** a selected suitable Dapr design
**When** two real hosts with independent sidecars and clients on each replica exercise projection-confirmed changes, reconnect/rejoin/restart, duplicates/out-of-order delivery and outages
**Then** all relevant authorized clients retain signal/detail compatibility, scoped groups, 16-entry/2,048-byte metadata limits, opaque keys, suppression above Debug and honest freshness/availability
**And** persisted projection evidence governs success; transport acknowledgement never supplies completion.

**Given** anonymous, wrong/conflicting/malformed tenant, forged group/scope or changed/expired authorization
**When** connections negotiate, join/rejoin or receive cross-replica delivery
**Then** application authorization denies before disclosure and no tenant/group leak or downstream mutation occurs on either replica
**And** sidecar scopes or caller app IDs create no tenant grant.

**Given** neither Dapr candidate meets the required behavior
**When** reproducible exact-profile gap evidence and alternatives are reviewed
**Then** only an architecture-owner decision may accept an isolated Redis exception with evidence, owner, exact paths and review/removal trigger
**And** unknown suitability or incomplete investigation stays unresolved; no exception is approved by this proposal.

**Given** a qualified and approved replacement
**When** the runtime transition is implemented
**Then** both host graphs, linked-source registration/options, AppHost/deployment/subscription assets, credentials/scopes/health, documentation and tests change together
**And** direct Redis runtime packages/configuration retire only after compatibility and rollback proof; no silent provider fallback is added.

**Given** completion is requested
**When** the real-process/sidecar matrix, logical persisted readback, compatibility/rollback and named decision evidence pass
**Then** the packet records the proven Dapr replacement or separately accepted exact-scope exception, exact identities/commands/results and limits, and synchronizes 3.17’s disposition
**And** skipped/unknown cases remain unproven rather than qualification or conformance claims.

## Prior builds


### 2-13-dapr-notification-distribution-qualification.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/2-13-dapr-notification-distribution-qualification.md

# Story 2.13: Dapr Notification Distribution Qualification

As an operator, I want notification distribution to use a qualified Dapr path wherever feasible, so infrastructure choice does not leak into application delivery contracts.

## Scope And Current Disposition

**Done on 2026-10-25 by an accepted exception.** The owner kept the opt-in SignalR Redis backplane under a scoped AD-34 exception and did not adopt a Dapr replacement. See [Disposition — 2026-10-25](#disposition--2026-10-25). Story 2.8 retains FR16 contract ownership. NFR5's primary-owner gap stays with Story 2.16; this story supplied supporting distribution and compatibility evidence. PRD §8.4 and AD-1/AD-8/AD-9/AD-10/AD-12 govern the work.

`ConfigureBackplane` in `src/Hexalith.EventStore/SignalRHub/SignalRServiceCollectionExtensions.cs` reads `BackplaneRedisConnectionString` or `EVENTSTORE_SIGNALR_REDIS` and calls `AddStackExchangeRedis` only when one is set. Gateway compiles this source through linked inputs. Both `src/Hexalith.EventStore/Hexalith.EventStore.csproj` and `src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj` reference `Microsoft.AspNetCore.SignalR.StackExchangeRedis`. This coupling is now the accepted exception `signalr-replica-distribution` in `docs/architecture/dapr-infrastructure-exceptions.yaml`.

Dependencies: Story 2.8's delivered notification contracts and existing authorization/group semantics are the compatibility baseline. Story 3.17 inventories the exception's paths and enforces them in its guard. Existing production, profile and release gates are unchanged.

## Disposition — 2026-10-25

**Decision.** On 2026-10-25 the owner accepted a scoped exception for the retained Redis backplane. The project has one maintainer, so the decision is `single-maintainer-attested`, not independent. No Dapr replacement, host-graph transition or Redis retirement happens. Source, test, project, AppHost and deployment files are unchanged by this disposition.

**Gaps that blocked a Dapr replacement:**

| Gap | Observation |
| --- | --- |
| Tenant enrollment | CFD-1 topics are `{tenantId}.{projectionType}.projection-changed`. `pubsub.redis` (Redis Streams) treats the shipped wildcard subscription `*.*.projection-changed` (`deploy/dapr/subscription-projection-changed.yaml`) as one literal stream, so no concrete tenant topic is delivered. Fan-out worked only with exact per-tenant subscriptions and an operator sidecar reload (`DaprRedisStreams_ExactTopicCatalogRollout_AddsTenantOnBothSidecars`, which failed sidecar readiness in the final full-class run and passed in a separate recheck). New tenants are not enrolled automatically. |
| Replica restart on a reused endpoint | With stock daprd `1.18.7`, the only stock runtime tested, the surviving host's remote ETag actor call fails after its peer restarts on the same internal gRPC endpoint. The case passed only with a disposable patched daprd built outside the repository (SHA-256 `a2721c252fffee9ba529826cca4ab7050c4367d994f8c4916730046a7a276df6`). No released runtime with the fix was identified. The stock-runtime failures are recorded at `git show bbfd0fada14ce11e137365637238af4fec2f7f7f:_bmad-output/implementation-artifacts/evidence/story-2-13/qualification-2026-10-21-restart-trace.md`. The final run gave the patched build to both proof sidecars. A restart on a fresh endpoint passes on stock daprd. |
| Production profile | The MVP target, self-hosted Kubernetes at `192.168.1.30`, runs an isolated one-replica Dapr `1.18.1`, below the AD-26 `1.18.3` floor. Story 3.21 selects no durable broker, runtime or binding-capable AD-36 issuer. Azure and AWS are outside MVP (owner, 2026-10-20). |

**Alternatives considered:** Dapr pub/sub fan-out with a per-replica consumer group (`consumerID: "{uuid}"`) is blocked by all three gaps. The `bindings.azure.signalr` output binding was not run: the owner excluded Azure from MVP on 2026-10-20, and the binding does not own self-hosted negotiation or group membership. One fixed topic with tenant filtering in the application would avoid enrollment, but changes the Story 2.8 / CFD-1 topic contract and the AD-36 topic-bound provenance. One EventStore replica with no multi-replica freshness claim (AD-26) needs no exception.

**What the Dapr candidate did prove locally** (test-only exact-topic `pubsub.redis` profile, two hosts, independent sidecars, shared `eventstore` app ID):

- Signal and scoped detail reached authorized clients on both hosts, with matching Dapr persisted readback and real projection composition.
- Other-tenant clients received nothing.
- Duplicate hints did not create duplicate completion.
- The serialized metadata ceilings (16 entries, 2,048 UTF-8 bytes) held on both hosts.
- Provider connection-reset and silent-discard outages ended with bounded caller cancellation, restored delivery and reconciled readback.
- Restart on a fresh endpoint passed with fresh authorization and rejoin. Restart on a reused endpoint passed only with the patched daprd.

The final full distribution class was 5 passed / 1 failed. The failure was a sidecar that did not become ready within 60 seconds, before the catalog case started.

The Redis backplane's own cross-host delivery passed in `SignalRRedisBackplaneRuntimeProofTests` in the final run. The same test failed twice with first-host readiness cancellation in the earlier 6ca1b4cb run; that cause was not established. When Redis is unreachable, the host still answers HTTP 200 and logs a `FailOpenFailure` diagnostic after about 6 seconds, and cross-replica messages are dropped. The final run is recorded under Verification below.

At disposition time on 2026-10-25, the existing Debug build of `c5d1c280d` also ran the transport-independent hub and backplane-wiring tests. They passed 39 of 39, with no errors, skips or not-run cases, between `17:36:20` and `17:36:22` UTC:

```sh
tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests -class '*ProjectionChangedHubTests' -class '*SignalRBackplaneWiringTests' -class '*SignalRHubEndpointTests'
```

They cover unauthenticated, wrong-tenant, missing-tenant and malformed-group joins, plus the opt-in backplane registration.

**Exception scope.** The exception covers cross-replica hub messages through `Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13`. It accepts a dependency that shipped before AD-34, for Development/test multi-instance runs; production runs one EventStore replica and needs no exception. Allowed paths are the SignalR registration, options, options-validation and Development-only runtime-proof files plus the two host projects, all listed in the register. Allowed configuration keys are `EventStore:SignalR:BackplaneRedisConnectionString` and `EVENTSTORE_SIGNALR_REDIS`. Negotiation, authentication, tenant authorization and group joins stay in the application hub. The exception does not grant:

- production eligibility, because AD-26 still decides the freshness-signal replica posture;
- any other Redis client, path or key;
- any fallback from a failed Dapr operation.

The register records the removal trigger.

**Acceptance outcome:**

| AC | Outcome |
| --- | --- |
| AC1 | Met. Gaps, alternatives and the owner are in this section and the register. |
| AC2 | Met locally for the Dapr candidate under the test-only profile. No Dapr design was selected, so delivery "through the selected Dapr design" does not apply; the retained Redis design's cross-host delivery passed in the Redis proof. |
| AC3 | Met for signal and detail, metadata bounds, fresh-endpoint restart and rejoin, and duplicates. Reused-endpoint restart passed only with the patched daprd. |
| AC4 | Partly met. The Dapr candidate's outages ended in bounded, cancellable failure. The retained Redis path fails open: hints are dropped while HTTP still succeeds. Canonical UI `Stale`/`Degraded`/`Unavailable`/`Unknown` states were not exercised; this story does not change UI freshness behavior. The open items are in `deferred-work.md`. |
| AC5 | Met for anonymous or expired connections, wrong, missing or malformed tenants, invalid provenance and denied rejoins. Conflicting tenant claims and in-place revocation were not established; they are in `deferred-work.md`. |
| AC6 | Not applicable. No replacement was approved, so host graphs stay unchanged and there is nothing to roll back. |
| AC7 | Met through the exception branch. Under AD-12, the record is this story's Verification section rather than an immutable packet. |


## Required Comparison

Compare the current self-hosted Redis topology with both candidates: Dapr pub/sub fan-out to every locally connected hub and `bindings.azure.signalr` output binding. Select no design by component name alone. Record exact runtime/client/component/provider versions, process topology, subscriptions, app IDs, scopes, authentication, and the supported operating envelope.

For each candidate record connection/negotiation ownership, transport compatibility, group/user targeting, authenticated group membership and rejoin, scale-out and replica delivery, ordering, at-least-once duplicates, outage/recovery/backpressure, tenant authorization, operational cost/limits, credentials, rollback, and observable gaps. A topic with competing consumers that delivers to one replica cannot prove delivery to all hubs holding relevant connections. An output binding does not by itself prove equivalence to self-hosted SignalR connection management.

## Acceptance Criteria

### AC1 — Operation-Level Design Or Gap Decision

**Given** the existing self-hosted topology and both Dapr candidates, **when** the capability comparison is evaluated, **then** each required operation/guarantee has exact-profile evidence or a recorded unresolved/gap result, alternatives, and an accountable owner; convenience and incomplete investigation cannot establish a permanent exception.

**Given** a suitable Dapr design is proven, **when** Architecture/Security/Test review the evidence, **then** the supported design and envelope are explicit. If neither candidate can meet required behavior, retain the specific reproducible gap and request an architecture-owner decision for an isolated Redis exception with exact paths, evidence, owner, and review/removal trigger. This story/proposal does not preapprove that decision.

### AC2 — Real Replica Delivery

**Given** at least two real application hosts with independent Dapr sidecars and clients connected to each host, **when** a projection confirms a changed tenant/domain/projection, **then** all authorized relevant clients on both hosts receive the compatible freshness signal through the selected Dapr design; clients outside the authorized scope receive none.

**And** retained evidence identifies which host owns each connection, subscription/fan-out behavior, group membership, and persisted projection result/version. A mock broadcaster, one host, one selected replica, API acceptance, or notification alone does not satisfy the gate.

### AC3 — Contract, Bounds, Reconnect, And Duplicate Behavior

**Given** signal-only and detail clients, **when** notifications cross replicas and clients disconnect/reconnect/rejoin or a host restarts, **then** `ProjectionChanged` and additive `ProjectionChangedDetail`, scoped groups, opaque metadata keys, maximum 16 entries/2,048 serialized UTF-8 bytes, and metadata-value suppression above Debug remain compatible.

**Given** duplicate/out-of-order delivery or a reconnect gap, **when** the client refreshes, **then** repeated signals do not create duplicate user-visible completion or mutate domain state, and projection/read-model evidence governs freshness and success. Record the supported duplicate/reconciliation behavior without inventing delivery ordering or exactly-once guarantees.

### AC4 — Outage And Honest Freshness

**Given** sidecar, component/provider, replica, or network unavailability, **when** publishing, distributing, reconnecting, or querying fails, **then** failure/recovery is bounded and cancellable and preserves honest `Stale`, `Degraded`, `Unavailable`, and fail-safe `Unknown` behavior under canonical UX authority.

**And** no automatic direct Redis/provider fallback, forged projection-confirmed success, unbounded retry, exposed credentials/internal endpoints, or silent authorization downgrade occurs. Retain outage, restore, reconnect, and client readback evidence.

### AC5 — Tenant And Group Denials

**Given** anonymous, unauthorized, wrong-tenant, conflicting/malformed tenant, forged group/scope, or expired-authentication input, **when** connections negotiate, join/rejoin, or receive a cross-replica notification, **then** application authorization fails before disclosure and no denied client joins/receives an unauthorized group or triggers downstream work.

**And** component scopes/app IDs never create tenant grants. Include two tenants with equivalent projection names, clients on both hosts, and reconnect after authorization changes; correlation and safe reason codes reveal no payload or tenant-private group data.

### AC6 — Atomic Transition And Rollback

**Given** an approved qualified replacement, **when** it is implemented under the existing execution gates, **then** both host dependency graphs, linked-source registration/options, credentials/component configuration, AppHost/deployment/subscription assets, scopes/health, documentation, and tests change together under AD-9.

**And** direct Redis runtime packages/configuration retire only after cross-instance compatibility and rollback proof. Preserve current behavior until the transition is qualified. A separately accepted exception must enter the final 3.17 inventory/guard with exact approved scope; no global provider exemption is allowed.

### AC7 — Completion Packet

**Given** completion is requested, **when** Architecture/Security/Operations/Test evaluate the immutable packet, **then** it binds source/spec/profile/component identities, comparison and decision, exact commands/results/UTC interval, replica/group/tenant scenario matrix, logical persisted readback, compatibility/rollback, redaction, limitations, and the approved disposition.

**And** completion records either a proven Dapr replacement or a separately accepted evidence-backed exception. Unknown suitability, missing service access, skipped replica/denial tests, or missing approval remains blocked/unproven; this planning artifact remains backlog until that future work passes.

## Implementation Tasks

**2026-10-23 evidence policy:** do not write under `evidence/`; record commands, pass/fail counts, commit SHA and CI run link in this story (architecture AD-12).

- [x] Evaluate both host projects and the linked SignalR source, then record the graph, contract and authorization baseline. The original `evidence/story-2-13/qualification.md` was removed under AD-12; the baseline is summarized under Scope and Disposition.
- [x] Add the two-candidate operation and profile matrix. It is summarized under Disposition and in the register.
- [x] Add the two-host, independent-sidecar proof: `SignalRDaprDistributionRuntimeProofTests.cs`, `SignalRDaprDistributionFixture.cs`, `SignalRDaprDistributionNode.cs` and `SignalRDaprNetworkFaultProxy.cs`, with `SignalRDaprProjectionDispatchProofTests.cs` for real projection composition. The Redis baseline test is unchanged.
- [x] Implement and run the signal/detail, restart/rejoin, duplicate, outage, metadata-bound and tenant-denial scenarios. The latest results are under Verification.
- [x] Record the design or gap decision. `docs/architecture/dapr-infrastructure-exceptions.yaml` now holds the accepted exact-scope exception.
- [x] Not applicable under the accepted exception: the transition task was conditional on a qualified replacement. Redis host graphs, AppHost and deployment assets stay unchanged.
- [x] Update `docs/concepts/dapr-infrastructure-boundary.md`, the register, architecture/PRD status statements, this story and `sprint-status.yaml` with the disposition and the 3.17 handoff.


## Verification Handoff

The proof tests are listed under Implementation Tasks. Build the integration test project, then run its executable with `-class` or `-method` filters, as in the final run below. The reused-endpoint restart case passes only when `HEXALITH_STORY_2_13_DAPRD_PATH` points at the patched daprd. With stock daprd it is expected to fail, which makes it the probe named in the register's removal trigger. These Tier-3 tests are not gated in CI.

## Earlier Verification Runs

Nine October 25 local runs before the final one repeated the qualification on successive revisions; one of them was a pinned Go reconstruction of the patched runtime. They are kept in Git history and were removed here to keep the story readable. Read them with `git show c5d1c280d8c1c1a207cd159d817f614e93c93130:_bmad-output/initiative-eventstore/archive-v6/implementation/2-13-dapr-notification-distribution-qualification.md`. Its earlier sections, mainly the "2696cf21 Continuation", hold the runtime paths, lifecycle commands, container identities and deps hashes that the final run below refers to as "preceding". Runs before October 23 lived in evidence folders removed by `6a0b6441f6d78a3007678a1d0ec336e9cb8ff961`, also in Git history.

The final run below is recorded as it was written. Its closing status sentence, which says the story was backlog and the register empty, predates the disposition above.


## Verification — October 25 c5d1c280 Continuation

Source revision: `c5d1c280d8c1c1a207cd159d817f614e93c93130`; CI run/link: none.
The Debug source-reference solution build passed. Runtime executions recorded
**112 passes and one failure**, including a separate passing catalog recheck.
The complete distribution class remains **5 passed / 1 failed**: the recheck
does not resolve its initial sidecar-readiness failure. No behavioral correction
is claimed; this Verification append is the only implementation change.

The starting tree was clean. HEAD, all root-declared checkouts and 17,613 measured
tracked/untracked source/configuration files stayed unchanged through build and
tests. Builds was `0c735503728e18de93937b1495abebcfa6e33f9a`, Commons
`1663028fb6d9f46a0bf17919edeb21bb99be1587`, Tenants
`3b60914ace5201a711fb51c1036d3679e0512ec8` and Platform
`5fa798f7d860a021feb8cccc35331271e3c9c802`. The build changed 56 selected outputs;
all 550 measured executable/DLL/deps/runtimeconfig outputs stayed identical from
build completion through all twelve before/after test boundaries. Hashes of the
selected daprd, installed daprd and Aspire CLI also stayed stable. Dapr CLI and
.NET installation files were not included in that executable hash inventory.
This establishes incremental-build and observed byte
stability, not complete compiler-input correspondence, atomic module-load identity
or clean reproducibility. No files were staged or committed, and no branch,
submodule, dependency, installed runtime or production graph was changed by this task.

The selected fixture runtime and installed runtime retain the exact paths,
versions and SHA-256 identities in the preceding 2696cf21 Verification section:
retirement `a2721c252fffee9ba529826cca4ab7050c4367d994f8c4916730046a7a276df6`,
installed `e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488`.
Observed SDK/.NET/xUnit/Dapr CLI/Aspire/Docker versions remain
`10.0.402`/`10.0.13`/`4.0.2`/`1.18.2`/`13.6.1`/`29.8.2`;
the exercised integration deps still name Dapr.Client `1.18.10` and
Microsoft.AspNetCore.SignalR.Client `10.0.13`. No Go tests or runtime builds were
repeated. System `go version` returned 127 (`go: command not found`); the earlier
pinned reconstruction and its failed full-suite results remain historical evidence.

Temporary receipts, reduced lifecycle output and scenario captures are under
`/tmp/story-2-13-20261025-c5d1c280-70d9j8_a`; no committed packet or validator
was introduced. Every recorded build/lifecycle/test command received:

```sh
export EnableKeycloak=false
export HEXALITH_STORY_2_13_DAPRD_PATH=/tmp/eventstore-2-13-retirement-oduc267u/daprd-retirement
export HEXALITH_STORY_2_13_EVIDENCE_DIRECTORY=/tmp/story-2-13-20261025-c5d1c280-70d9j8_a/scenario-output
export R10A2_EVIDENCE_DIRECTORY=/tmp/story-2-13-20261025-c5d1c280-70d9j8_a/redis-output
IT=tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net10.0/Hexalith.EventStore.IntegrationTests
SERVER=tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests
APPHOST=src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj
```

Only the two proof sidecars consume the retirement selection; composed AppHosts
and Direct retain installed daprd. Build and test commands ran sequentially,
with read-only observations during distribution. All test rows have zero runner
errors, skips and not-run cases. UTC intervals below are on 2026-10-25.

| Exact command, expanding the aliases above | Result | UTC interval |
| --- | --- | --- |
| `dotnet build Hexalith.EventStore.slnx -c Debug -m:1 -p:UseHexalithProjectReferences=true` | Passed; 0 warnings/errors | `16:12:08.991372–16:14:40.011229` |
| `"$IT" -method '*DaprRedisStreams_ReplicaRestart_ReauthorizesAndReconcilesPersistedState'` | 1 passed | `16:15:24.215133–16:16:40.579186` |
| `"$IT" -class '*SignalRDaprDistributionRuntimeProofTests'` | 5 passed, 1 failed; no `-stopOnFail` | `16:16:45.964126–16:22:49.276060` |
| `"$SERVER" -class '*ETagActorTests' -class '*SignalRProjectionChangedBroadcasterTests' -class '*DaprProjectionChangeNotifierTests' -class '*DaprProjectionChangeNotifierSignalRTests' -class '*ProjectionChangedNotificationValidatorTests' -class '*DomainServiceWorkloadAssertionHandlerTests'` | 102 passed | `16:22:52.433813–16:22:53.285620` |
| `"$IT" -class '*SignalRDaprProjectionDispatchProofTests' -class '*ValidProjectionRoundTripE2ETests'` | 2 passed | `16:23:00.105879–16:23:59.173669` |
| `"$IT" -class '*SignalRRedisBackplaneRuntimeProofTests'` | 1 passed | `16:24:02.269306–16:27:15.258183` |
| `"$IT" -method '*DaprRedisStreams_ExactTopicCatalogRollout_AddsTenantOnBothSidecars'` | Separate recheck: 1 passed | `16:27:52.285368–16:28:28.307272` |

The failed catalog case never reached rollout: `SignalRDaprDistributionFixture.StartAsync`
line 66 failed starting the first sidecar, PID `61713`. Node `StartSidecarAsync`
line 227 polls `/v1.0/healthz`; `WaitForHealthyAsync` line 380 reported that
`http://127.0.0.1:42985/` did not become healthy within **60 seconds**. Retained
diagnostics repeatedly report `dapr is not ready: [runtime internal-placement-service]`
(the component order also varies). Near the deadline they show a cancelled
`tenants` invocation and subscription startup. These bounded diagnostics identify
the failed phase, not why startup stalled. The read-only command
`docker logs --since 2026-10-25T16:21:40Z --until 2026-10-25T16:22:55Z dapr_placement`
returned eight lines; its retained warning subset contains three cancelled-stream
warnings without a proven association to the pending readiness component.
The original failure has no catalog before/after manifest. No timeout budget was increased,
no failure was waived, and the one passing focused recheck supplies no causal fix.

The unchanged Development profile is the preceding section's exact-topic
`pubsub.redis` v1 / `consumerID: "{uuid}"`, `state.redis` v1, shared `eventstore`
identity and independent proof sidecars. Signal/detail, duplicate/reconciliation,
replacement-identity denied rejoins, anonymous/expired connections, wrong/missing/
malformed tenant joins and invalid provenance checks passed. Conflicting tenant
claims and in-place revocation remain unestablished. Caller budgets, authorization,
16-entry/2,048-serialized-byte ceilings and the 15-second signal wait are unchanged.

Both reused-endpoint runs proved initial second-host ETagActor ownership and Dapr
persisted version/ETag `1` → `2`, fresh authorized membership, acceptance of
exactly 2,048 serialized bytes and rejection of 2,129/2,050/2,060-byte vectors
on both hosts. The following observations are synthetic-state recovery, not
projection completion or canonical UI freshness; the fresh endpoint is comparison only.

| Run | Original → restored host / sidecar PIDs | Internal gRPC port | Logical Dapr read-model key |
| --- | --- | --- | --- |
| Focused reused | `12574/12651` → `21729/37924` | `40075` → `40075` | `story-2-13:tenant-a-3f0b01a46f01:restart-3f0b01a46f01-2` |
| Full-class reused | `54013/54107` → `60407/75427` | `42521` → `42521` | `story-2-13:tenant-a-f6d59f67d126:restart-f6d59f67d126-0` |
| Full-class fresh comparison | `40199/40236` → `47698/59671` | `40479` → `33895` | `story-2-13:tenant-a-44d9539c648b:restart-44d9539c648b-3` |

Reset closed **29** connections and refused **1,740** reconnects; publication
returned `DaprException` after **69.2077 ms**. Blackhole discarded **4,694** bytes
with zero proxy disconnects/rejections; publication cancelled after **1,999.6966 ms**.
Both hosts' faulted reads ended with `OperationCanceledException` in
**1,999.3008–2,006.2357 ms**, against the unchanged 2,000 ms caller / 5,000 ms
outer bounds. Both cases read restored versions `[1,1]` / ETags `["1","1"]`,
then final version/ETag `2` / `"2"`; denied clients received no hints during four
concurrent one-second signal/detail reads in each outage case. Publication
remains `unknown-until-reconciliation`, with no canonical UI freshness,
saturation/backpressure, retention or production-envelope proof.

The separate catalog recheck observed no new-tenant delivery before rollout
during two concurrent one-second reads. It stopped both sidecars and started
both after adding exact subscriptions, preserving hosts `92380`/`97264` and
connections `-WXGP47sBaZb8D_MAZr7LQ`/`8FgYRdtMxazP9OxfcOmjtQ`; sidecars changed
from `92429`/`97333` to `2745`/`2887`. Fresh-control signal/detail reached both,
with Dapr versions/ETags `1` → `[2,2]` and no other-tenant hints during two
concurrent one-second detail reads followed by two concurrent one-second
tenant-boundary signal observations. The after-rollout manifest, relative to
`HEXALITH_STORY_2_13_EVIDENCE_DIRECTORY`, is
`topic-catalog-after-rollout-20261025T1627525359250Z-7d010a314c1142d1b6456ccaa458155b/manifest.json`.
It binds `AddedTopic` = `tenant-b-b07f76ea7a88.catalog-b07f76ea7a88.projection-changed`
to subscription hash `bf3116d42027a058548eff130a77f64b2f1b722e11a152196e26666ad63eb48d`
and `FreshControlTopic` = `tenant-b-b07f76ea7a88.catalog-fresh-b07f76ea7a88.projection-changed`
to subscription hash `49eb630b786ff31d91929291e0335013338be4ab066f72ba2ed6bc9d1f3384a9`.
This proves neither automatic enrollment nor live subscription refresh and
does not replace the failed full-class setup.

The real-projection case recorded command `Completed`, one event, `ProjectionBacked`
counts `1`/`1` and equal authoritative ETag `"Y291bnRlcg.xPjbnvfaK0-TUlm6OZ56iA"`.
Host/sidecar PIDs were `3991/4165` and `4428/4470`; authorized connections
`f_6fHVZMccZARsgLtj3uOw` and `l_11a_VYmoNuv7RQ3BJGzQ` received signal/detail
with scope `counter-status`, `change-kind=counter-projection-updated`. Other-tenant
connections `IH0R-y1wyhRzJQSncc3VJw` and `5XjNVoMoKGhg5jB2iGW5sg` received
neither in four concurrent one-second channel reads. Synthetic tenant
`tenant-a-02ba9aa91388459a882faceac9f43031` and its `.counter.projection-changed`
topic, aggregate `distribution-projection-f28fcf5cf15c45e7971ab0df94dba8a5`, and
correlation `a5a4b109-6d82-4ab8-a85c-8332464794c3` bind the logs and readback.
Its generated pubsub/state hashes match the preceding real-projection table;
its scenario-specific `subscription-0.yaml` hash is
`8ce29b936706cedbbe4e30c237caff9029d71a81aa2e9061b0fc851348838fce`.
This remains optional legacy detail under the test-only profile.

Redis's transport-only comparison recorded origin/target PIDs `9944`/`24827`,
signal delivery in **19 ms**, detail/clipping and the two-second disabled-backplane
negative control. Unreachable-Redis host `63493` accepted HTTP 200 while its
`RedisConnectionException` / `FailOpenFailure` diagnostic measured **5,961.0139 ms**;
HTTP acceptance proves no notification delivery or projection freshness. The
report's static `dotnet test ... --filter` template was not executed; the direct
executable command above is authoritative.

Current owning-output DLL SHA-256 identities follow. Their deps hashes match
the preceding 2696cf21 table where listed; the full 550-output inventories include
the actual host copies and both separate test runners.

| Output under its owning project's `bin/Debug/net10.0/` | SHA-256 |
| --- | --- |
| `Hexalith.EventStore.dll` | `2a7a74f0435bceb1f54d17fff7ebbb75c34488f3ec6c1384b03ba92e2db17fee` |
| `Hexalith.EventStore.Server.dll` | `a51873282c16c35124fe1bb6f187c072c2f68ff39ad1317a9115302e22222c10` |
| `Hexalith.EventStore.Gateway.dll` | `3fdd6de7e5b05d4160158a73cba9969636002d4678ccd46f153fa9082e7cb28e` |
| `Hexalith.EventStore.Sample.dll` | `09ca5d365f5d53257304ce764fdb1a8bdc39d53d667338ac3dde06fa7ee9440f` |
| `Hexalith.EventStore.AppHost.dll` | `099af411eaed6dcc94db4ec4812392a8791975db8a47e47a9bf6435a09a9bb09` |
| `Hexalith.EventStore.IntegrationTests.dll` | `99fd667bbabb87b24e6a45aec97255142de4ca90df5c15a5392e7e8360b517f0` |
| `Hexalith.EventStore.Server.Tests.dll` | `69bde96c13d42495cc9f4583137cee3fecdf0872263f47c7dea570bb3a8c296b` |

Lifecycle reused the exact ordered baseline and auxiliary commands in the preceding
2696cf21 section, with the same explicit AppHost and `--non-interactive` arguments.
Baseline start/wait/describe/stop preceded build (AppHost/CLI `57108/56909`). The
auxiliary start, EventStore/sample/sample-sidecar waits, EventStore/sidecar stops
and describe ran twice: after build (`90341/90191`), then before the catalog recheck
(`80528/80424`). Explicit AppHost stops followed server controls and the catalog
recheck. Projection/Direct fixtures owned their intervening AppHosts; final
describes followed Redis and the catalog cleanup. All lifecycle commands returned
0. Each auxiliary describe retained sample/sidecar Running/Healthy, EventStore
Finished with exit **134**, and its sidecar Finished with exit **0**; successful
CLI stop commands do not establish the cause of exit 134.

Read-only support inspections at `16:11:14`, `16:17:04` and `16:28:43 UTC`
matched the preceding Redis/placement/scheduler container IDs, image IDs/digests,
start times and running states; Redis remained `6.2.21`. Initial observation also
found a separate Tenants workspace's six sidecars on shared `50005`/`50006`
endpoints, including sample `99761` and EventStore `99966`, started at `16:10:13`.
The in-distribution observation retained first proof sidecar `44893` plus auxiliary sample,
admin, admin UI, sample API/UI and Tenants/API participants. These observations
establish no exclusive placement, backend ownership or unobserved-interval topology.
No unrelated process or shared service was stopped or reconfigured by this task.

Final explicit-AppHost describe found no running AppHost. The expanded
`16:28:43.247486 UTC` scan found no matching EventStore/Tenants native executables
or dotnet assembly/project paths, daprd executable or Dapr CLI with `--app-id`.
This is the observed selector's scope, not absence of every machine process.
Inotify stayed `1,048,576`; final accessible scanning counted 3,424 watch lines
across 8,079 readable fdinfo files, with 36 inaccessible/disappeared entries.
No sysctl write was needed.

The current full-class startup failure, prior projection/Direct and Redis failures/
identity ambiguities, pinned Go full-suite failures, historical Contracts validator
blocker and missing CI remain open. Passing current comparisons resolve none of
those causes. Production runtime/broker/binding-capable issuer, shipped enrollment,
canonical completion/freshness faults, atomic both-host transition/rollback and
authorized disposition remain gated. Story 2.16 retains NFR5 primary ownership.
Story `backlog`, spec/sprint `in-progress`, frozen intent, whole-story checkboxes
and `accepted_exceptions: []` are unchanged.

Post-append `bash scripts/check-committed-files.sh` passed (9,096 tracked entries),
and `git diff --check` passed. Preservation checks confirmed the prior story
prefix and unchanged active spec, sprint file and exception register.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR16 in the approved v6 planning sources.
- R17 — NFR5 in the approved v6 planning sources.
- R21 — NFR12 in the approved v6 planning sources.
- R24 — NFR15 in the approved v6 planning sources.
- R25 — NFR16 in the approved v6 planning sources.
