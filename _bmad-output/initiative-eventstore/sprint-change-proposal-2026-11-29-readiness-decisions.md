---
date: '2026-11-29'
status: approved
approved: '2026-11-29'
approval: 'Owner (Administrator / sole maintainer) explicitly approved the proposal and authorized applying P-1 through P-12 immediately, with Path C1 AD-5/AD-26/AD-34 amendment routed to bmad-architecture.'
mode: batch
change_scope: major
escalation: 'Triggered for Story 4.16 (OR4 / G-APPEND): switching from Path A (wait for upstream Dapr 1.20 RC; upstream issue dapr/dapr#11244 stays open as future reference only) to Path C1 (PostgreSQL storage trigger + StateRevision + DB role isolation under an AD-34 exception) requires formal bmad-architecture amendment to AD-5, AD-26, and AD-34. The remaining four items (Story 4.6, OR6, OR21, OR30) are Minor/Moderate and applied on 2026-11-29.'
routed_to: 'Product Owner / Developer (P-1..P-3, P-5..P-9, P-11..P-12 applied 2026-11-29) and System Architect via bmad-architecture (P-4, P-10 Path C1 amendment)'
trigger: 'Implementation readiness assessment (2026-11-29, Concern #2): Story 4.6 awaiting-operator, Story 4.16 externally blocked on Dapr 1.20 RC, and PRD §12 items OR6, OR21, and OR30 awaiting owner decisions.'
starting_point: implementation-readiness.md
supersedes_decisions:
  - 'sprint-change-proposal-2026-11-25.md D1 (Path A / Dapr 1.20 RC wait) and D2 (deferring R-E1 on upstream wait); upstream issue dapr/dapr#11244 filed under D6 remains as future reference only.'
---

# Sprint Change Proposal: Phase 4 Readiness Decisions & G-APPEND Path C1 Pivot

**Date:** 2026-11-29  
**Project:** `eventstore`  
**Workflow Mode:** Batch  
**Change Scope:** **Major** (Story 4.16 Path C1 architecture amendment) · **Moderate** (Stories 2.20 & 3.24 backlog additions) · **Minor** (Story 4.6, Story 2.15, and OR6/G-NFR18 closures)

---

## 1. Issue Summary

### 1.1 Problem Statement

The `2026-11-29` implementation readiness assessment (`_bmad-output/initiative-eventstore/implementation-readiness.md`, Concern #2) surfaced five unresolved owner-decision and operator-hold items blocking sprint execution and MVP release readiness:

1. **Story 4.6 (`awaiting-operator`):** Already holds `jpiquot`'s recorded `2026-10-31` planning approval and downstream authorization for `spec-dapr-global-event-ordering-v2.md` (normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`), while sharded runtime implementation is explicitly outside Phase 4 MVP scope (`prd.md:331`, §9.2). Leaving Story 4.6 indefinitely in `awaiting-operator` stalls Epic 4 tracking on post-MVP production-trace inputs.
2. **Story 4.16 (`OR4` / `G-APPEND`):** Decision D1 (`sprint-change-proposal-2026-11-25.md`) parked `G-APPEND` on an unforecastable upstream wait for **Dapr 1.20 RC**. No `v1.20.0*` tag or upstream commitment exists, leaving Phase 4 MVP with no actionable delivery path for NFR7 class (c) silent event overwrite protection.
3. **PRD §12 `OR6` (`G-NFR18` / Story 6.7):** `docs/reference/aot-and-trimming-posture.md` was updated post-closure (adding single-file-publish `Assembly.Location` and MSBuild-only guard scope notes) to SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61`. Passing tests are recorded (`AotTrimmingPostureTests` 8/8, `ReleasePackageManifestTests` 127/127), leaving only owner re-attestation pending.
4. **PRD §12 `OR21` (Story 2.15 & gateway GET fallback):** Story 2.15 completed all generated-controller tasks, 4 review passes, and 11,512 Release tests, held in `review` solely by the now-retired custom Story 9.2 seal machinery (`sprint-change-proposal-2026-11-29.md`). Meanwhile, `CommandStatusController` (`GET /api/v1/commands/status/{messageId}`) still retains Story 4.2's `ICommandCorrelationIndex` fallback without a scheduled retirement owner.
5. **PRD §12 `OR30` (MediatR `15.0.0` license disposition):** `references/Hexalith.Builds/Props/Directory.Packages.props:372` pins `MediatR` `15.0.0` (dual-licensed **RPL-1.5** / Lucky Penny Software commercial license), referenced directly by `Hexalith.EventStore` (host) and MIT-licensed release packages `Hexalith.EventStore.Gateway` and `Hexalith.EventStore.Server`. No owner disposition was recorded before release.

### 1.2 Discovery Context & Supporting Evidence

- `implementation-readiness.md` (2026-11-29, Concern #2, lines 45–53)
- `prd.md` §11.4 gate table (`L731–L749`) and §12 Owed Refinements (`L765–L805`)
- `spec-4-6-global-position-sharding-spec-renegotiation-2.md` (`L125–L209`, recorded 2026-10-31 approval and 34/34 local mechanics)
- `spec-4-16-append-write-once-conformance-through-enforced-envelope.md` (`L238–L278`, Dapr 1.19.2 NO-GO screen)
- `docs/reference/aot-and-trimming-posture.md` (verified SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` on 2026-11-29) and `spec-6-7-aot-and-trimming-posture-reference.md` (`L134–L141`)
- `spec-2-15-messageid-only-command-status-identity.md` (`L1–L251`, 4 review passes, 11,512 Release tests) and `src/Hexalith.EventStore/Controllers/CommandStatusController.cs` (`L24–L35`)
- Codebase audit of `MediatR` usage across `src/Hexalith.EventStore/`, `src/Hexalith.EventStore.Gateway/`, and `src/Hexalith.EventStore.Server/`: only **2 requests** (`SubmitCommand`, `SubmitQuery`), **2 handlers** (`SubmitCommandHandler`, `SubmitQueryHandler`), **4 pipeline behaviors** (`LoggingBehavior`, `ValidationBehavior`, `AuthorizationBehavior`, `RouteCatalogEligibilityBehavior`), and **3 controllers** (`CommandsController`, `QueriesController`, `ReplayController`).

---

## 2. Impact Analysis

### 2.1 Epic Impact

| Epic | Impact | Specific Changes |
| --- | --- | --- |
| **Epic 2** | **Moderate** | Close Story `2.15` (`done`); add **Story `2.20`** (`backlog`) to retire the gateway `GET /api/v1/commands/status/{messageId}` correlation fallback under NFR12. |
| **Epic 3** | **Moderate** | Add **Story `3.24`** (`backlog`) to replace `MediatR` in `Hexalith.EventStore`, `Gateway`, and `Server`; coordinate SemVer-major public-API classification with Story `3.18`. |
| **Epic 4** | **Major** | Close Story `4.6` (`done`, planning-only spec approval); track Section 7 empirical qualification and v2 runtime implementation as post-MVP follow-up. Pivot Story `4.16` from Path A (Dapr 1.20 RC wait) to **Path C1** (PostgreSQL storage trigger + `StateRevision` + 5.6/5.7 DB role isolation under AD-34 exception), pending `bmad-architecture` amendment. |
| **Epic 6** | **Minor** | Story `6.7` remains `done` with updated `2026-11-29` `single-maintainer-attested` review of `99395b0a…`; close retro items `epic-6-retro-item-5` and `epic-6-retro-item-6`. |
| **Epics 1, 5, 7, 8, 9** | **None (status unchanged)** | Stories `5.6` / `5.7` DB-role and per-app state isolation remain mandatory prerequisites for Story `4.16` Path C1. |

### 2.2 Artifact Conflicts & Required Updates

- **PRD (`prd.md`):** Update `G-NFR18`/`OR6` (PASS/Resolved), `G-STATUS-ID`/`OR21` (Story 2.15 done; Story 2.20 scheduled for gateway GET retirement), `OR30` (Story 3.24 MediatR replacement), and `G-APPEND`/`OR4` (Path C1 PostgreSQL storage enforcement under AD-34 exception; MVP write-once guarantee scoped to the supported PostgreSQL production profile).
- **Epics (`epics.md`):** Add Stories `2.20` and `3.24`; update Epic 2/3/4 story sets and reconciliations for `2.15`, `4.6`, `4.16`, and `6.7`.
- **Architecture (`architecture.md`):**
  - *Direct status updates:* `MediatR license posture`, `Command-status identity`, and `Native AOT and trimming posture` rows in Implementation Status.
  - *Formal `bmad-architecture` amendment required:* `AD-5`, `AD-26`, `AD-34`, `docs/architecture/dapr-infrastructure-exceptions.yaml`, and the `NFR7 class (c)` status row to codify **Path C1** (PostgreSQL PL/pgSQL immutability + `StateRevision` trigger, `SourceErasurePending` delete gate, DB role separation, retirement of in-`daprd` HMAC verifier, and PostgreSQL-scoped MVP exception).
- **UI/UX (`ux.md`, `DESIGN.md`, `EXPERIENCE.md`):** No UI/UX flows, screens, or interaction patterns are affected.
- **Owning Specs & Tracker:** Update `spec-6-7`, `spec-2-15`, `spec-4-6-...-2`, `spec-4-16`, `sprint-status.yaml`, and `deferred-work.md`.

### 2.3 Technical Impact

- **Story 4.16 (Path C1):**
  - *EventStore C#:* Small change — add monotonic `long StateRevision` to `AggregateMetadata` incremented by `+1` on every `AggregateActor` / `EventPersister` save. Zero application SQL, zero Dapr SDK/runtime fork, `IActorStateManager` remains the sole persistence boundary.
  - *Platform PostgreSQL schema:* One ~40-line PL/pgSQL trigger owned by the DBA/migration role on Dapr's `state` table (`BEFORE UPDATE` reject on `:events:*`; `BEFORE INSERT` reject non-null `expiredate` and post-erasure inserts; `BEFORE UPDATE` `NEW.stateRevision = OLD.stateRevision + 1` and non-regressing `currentSequence` on `:metadata`; `BEFORE DELETE` on `:events:*` allowed only when `sourceErasurePending = true`).
  - *DB role isolation (5.6/5.7):* `eventstore` runtime DB user receives DML only (cannot alter/drop triggers); `eventstore-admin` receives read-only `SELECT`.
- **Story 3.24 (MediatR replacement):** Removes `MediatR` (`15.0.0`) from `Hexalith.EventStore`, `Hexalith.EventStore.Gateway`, and `Hexalith.EventStore.Server` (replacing 2 requests, 2 handlers, 4 behaviors, 3 controllers with a lightweight EventStore-owned pipeline). Removes `MediatR.IRequest<T>` / `IRequestHandler<,>` / `IPipelineBehavior<,>` from public types in `Server` and `Gateway`, requiring **NFR12 SemVer-major** classification in Story `3.18`.
- **Story 2.20 (Gateway GET fallback retirement):** Removes `ICommandCorrelationIndex` lookup fallback from `CommandStatusController.GetCommandStatus` (`GET /api/v1/commands/status/{messageId}`), requiring **NFR12** deprecation/breaking classification and direct GET negative tests.

---

## 3. Recommended Approach

**Hybrid: Direct Adjustment (Stories 4.6, 2.15, 2.20, 3.24, OR6) + Targeted Architecture Amendment (Story 4.16 Path C1).**

- **Why Direct Adjustment for 4.6, OR6, OR21, OR30:** Every artifact, test suite, or small bounded story already fits cleanly inside Epics 2, 3, 4, and 6 without rollback or MVP goal loss.
- **Why Path C1 over Path A / B / C2 for Story 4.16:**
  - *Path A (Dapr 1.20 RC wait):* Indefinite schedule block with no upstream commitment.
  - *Path B (private Dapr fork of `daprd`, `components-contrib`, `dotnet-sdk`):* Unsustainable 3-repo rebase/CVE tax and custom `Dapr.Actors` NuGet package for a solo maintainer.
  - *Path C2 (pure operating envelope without DB constraints):* Breaks under multi-replica Kubernetes failover unless HA is sacrificed (`replicas: 1` + `Recreate`) or a complex distributed fencing service is built.
  - *Path C1 (PostgreSQL trigger + `StateRevision` + DB role isolation under AD-34):* Solves silent overwrite at the actual PostgreSQL serialization point in ~40 lines of SQL + one integer field, preserves standard upstream Dapr and `IActorStateManager`, survives multi-replica failover, and unblocks `G-APPEND` on a forecastable 1–2 week horizon.
- **Rollback:** Not viable; reverting completed 2.15, 4.6, or 6.7 work would discard verified artifacts without resolving any blocker.

### Effort, Risk & Timeline

| Work Item | Scope | Est. Effort | Risk |
| --- | --- | --- | --- |
| Apply planning/spec/tracker updates (`P-1`–`P-12`) | Minor/Moderate | < 0.5 day | Low |
| `bmad-architecture` Path C1 amendment (`AD-5`, `AD-26`, `AD-34`, `dapr-infrastructure-exceptions.yaml`) | Major | 0.5–1 day | Low–Medium |
| Story `4.16` Path C1 implementation + Platform PostgreSQL trigger & race/falsification proof | Major (after arch) | 1–2 weeks | Medium (trigger/schema coupling mitigated by integration tests) |
| Story `2.20` Retire gateway GET correlation fallback | Moderate | 1–2 days | Low (NFR12 client impact documented) |
| Story `3.24` Replace MediatR in Host/Gateway/Server | Moderate | 2–3 days | Low–Medium (NFR12 SemVer-major surface on `Server`/`Gateway`) |

---

## 4. Detailed Change Proposals

### 4.1 Stories & Specs

#### P-1 · Story 6.7 Spec (`_bmad-output/initiative-eventstore/tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-aot-and-trimming-posture-reference-plan.md`)
**Section:** Verification (after line 141)

**OLD:**
```markdown
  - The page SHA-256 is now `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61`. The owner attestation above covers `babd1cd1…`, so re-attestation of this digest is pending.
```

**NEW:**
```markdown
  - The page SHA-256 is now `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61`.
- **Owner re-review (2026-11-29):** `single-maintainer-attested` by `Administrator` (`jpiquot`). Verified `docs/reference/aot-and-trimming-posture.md` at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` (post-closure additions: single-file-publish `Assembly.Location` note and MSBuild-only guard scope note). Closes PRD §12 `OR6` and satisfies `G-NFR18` (`sprint-change-proposal-2026-11-29-readiness-decisions.md`). This is an owner review, not an independent review.
```

**Rationale:** Closes `OR6`, `G-NFR18`, and Epic 6 retrospective items 5 and 6 against the exact verified file digest.

---

#### P-2 · Story 2.15 Spec (`_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-messageid-only-command-status-identity-plan.md`)
**Section:** Frontmatter (`L5`) & Verification (append after `L188`)

**OLD (Frontmatter L5):**
```yaml
status: 'in-review'
```

**NEW (Frontmatter L5):**
```yaml
status: 'done'
```

**NEW (append to Verification after L188):**
```markdown

**Closure disposition (2026-11-29):**
- Story 2.15 (generated-REST `Location` slice, `G-STATUS-ID`) is closed `done` by owner approval (`sprint-change-proposal-2026-11-29-readiness-decisions.md`). All four review passes and 11,512 Release tests passed; the custom Story 9.2 seal hold (`SEAL_MISSING` / `ATTESTATION_MISSING` / `ACHIEVED_BELOW_REQUIRED`) was retired by `sprint-change-proposal-2026-11-29.md`.
- The separate gateway `GET /api/v1/commands/status/{messageId}` correlation-index fallback is scheduled for retirement under NFR12 in dedicated **Story 2.20** (`OR21`).
```

**Rationale:** Removes the stale Story 9.2 seal hold and records owner closure of Story 2.15 while preserving clean separation for Story 2.20.

---

#### P-3 · Story 4.6 Handoff Spec (`_bmad-output/initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-global-position-sharding-spec-renegotiation-plan.md`)
**Section:** Append Closure Disposition after `L209` (original `spec-4-6-global-position-sharding-spec-renegotiation.md` and `spec-dapr-global-event-ordering-v2.md` remain byte-untouched)

**NEW (append after L209):**
```markdown

## Owner Closure Disposition (2026-11-29)

Per `sprint-change-proposal-2026-11-29-readiness-decisions.md`, Story 4.6 (`4-6-global-position-sharding-spec-renegotiation`) is closed `done` for its **planning-only specification renegotiation scope**, satisfied by the `2026-10-31` `jpiquot` approval of `spec-dapr-global-event-ordering-v2.md` (normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`) and verified local mechanics (`spec-4-6-local-position-mechanics.md`, 34/34 passing).

- **Runtime authority unchanged:** Frozen `spec-dapr-global-event-ordering.md` (v1 single global allocator) remains the sole runtime authority.
- **Post-MVP follow-up:** Section 7 empirical production-provider qualification (requiring a production trace and ratified provider/topology profile) and any v2 sharded-allocator implementation remain explicitly outside Phase 4 MVP scope (`prd.md` §9.2) and require a separate implementation story and authorization.
```

**Rationale:** Satisfies FR24's approved-successor-spec requirement and unblocks Epic 4 tracking without falsely claiming runtime sharding implementation or production evidence.

---

#### P-4 · Story 4.16 Spec (`_bmad-output/initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md`)
**Section:** Append after `Capability Recheck — 1.19.2 Tuple (2026-11-25)` (frozen block stays intact until `bmad-architecture` completes the AD-5/AD-26/AD-34 amendment)

**NEW (append at end of file):**
```markdown

## Capability Path Supersession — Path C1 Selected (2026-11-29)

**Owner decision (`sprint-change-proposal-2026-11-29-readiness-decisions.md`):** Supersedes 2026-11-25 decisions D1 (Path A / wait for upstream Dapr 1.20 RC), D2, and D6. Path B (private Dapr fork) and Path C2 (pure operating envelope without storage enforcement) are declined.

- **Selected path (Path C1):** PostgreSQL storage-level immutability and optimistic-revision enforcement under an explicit **AD-34 PostgreSQL profile exception**, combined with Stories `5.6`/`5.7` DB role isolation:
  1. Add monotonic `long StateRevision` to `AggregateMetadata`, incremented by `+1` on every `AggregateActor` / `EventPersister` save through standard `IActorStateManager` (no application SQL, no Dapr fork).
  2. Platform owns a PostgreSQL PL/pgSQL trigger (owned by the DBA/migration role, not the runtime role) on Dapr's `state` table enforcing: (a) `BEFORE UPDATE` rejection on `:events:*` keys (aborts entire Dapr `Multi` batch on conflict), (b) `BEFORE INSERT` rejection of non-null `expiredate` and post-erasure inserts, (c) `BEFORE UPDATE` `NEW.stateRevision = OLD.stateRevision + 1` and non-regressing `currentSequence` on `:metadata`, and (d) `BEFORE DELETE` on `:events:*` permitted only when `sourceErasurePending = true`.
  3. Stories `5.6`/`5.7` enforce DB role separation (`eventstore` runtime role has DML only and cannot alter/drop triggers; `eventstore-admin` has read-only `SELECT`).
  4. The in-`daprd` HMAC erasure-capability verifier requirement from the 2026-11-01 design is retired in favor of DB-role isolation plus the `sourceErasurePending` gate.
- **Next gate:** Routed to `bmad-architecture` (Major scope) to formally amend `AD-5`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml`, after which this spec's frozen intent and `AC1–AC11` will be updated for Path C1 execution. Story 4.16 remains `backlog` and `G-APPEND` remains `FAIL/BLOCKED` until implementation and prevention/falsification proof pass.
```

**Rationale:** Replaces the indefinite Dapr 1.20 RC block with an actionable, pragmatic architecture path while respecting frozen-intent governance until `bmad-architecture` lands the formal AD amendments.

---

### 4.2 Epics (`_bmad-output/initiative-eventstore/archive-v6/epics.md`)

#### P-5 · Epic 2 — Reconcile Story 2.15 & Add Story 2.20

**Story 2.15 (`L2193`) OLD:**
```markdown
**Current reconciliation (2026-11-20).** The tracker records `review` and the spec records `in-review`. G-STATUS-ID still requires assurance for the generated-link contract. OR21 tracks the separate gateway GET compatibility decision.
```

**Story 2.15 NEW:**
```markdown
**Current reconciliation (2026-11-29).** Done. Owner closed Story 2.15 for the generated-REST `Location` slice (`sprint-change-proposal-2026-11-29-readiness-decisions.md`; custom Story 9.2 seal hold retired `2026-11-29`; 4 review passes and 11,512 Release tests passing). Story 2.20 owns retiring the gateway `GET /api/v1/commands/status/{messageId}` correlation fallback under NFR12 (`OR21`).
```

**Add Story 2.20 immediately after Story 2.19 (`L2276`):**
```markdown

### Story 2.20: Retire Gateway Command-Status Correlation Fallback

As an API maintainer,
I want the gateway `GET /api/v1/commands/status/{messageId}` endpoint to resolve status strictly by `MessageId` without falling back to `ICommandCorrelationIndex`,
So that command-status identity is consistent endpoint-wide under AD-17 and AD-32 with explicit NFR12 compatibility disclosure.

**Requirements coverage:** Primary OR21 gateway compatibility closure; supports FR12-C3, FR12-C4, NFR12; gate G-STATUS-ID (endpoint-wide conformance).

**Architecture constraints:** AD-17 and AD-32 (`CorrelationId` is diagnostic only and never addresses a status resource); NFR12 deprecation/breaking-change policy coordinated with Story 3.18.

**Dependencies:** Completed Story 2.15 (`done`); Story 3.18 NFR12 compatibility classification for affected clients.

**Acceptance Criteria:**

**Given** a command accepted with distinct `MessageId` and `CorrelationId`
**When** a caller requests `GET /api/v1/commands/status/{correlationId}` directly on the gateway
**Then** the gateway returns `404 Not Found` and does not fall back to `ICommandCorrelationIndex`
**And** `GET /api/v1/commands/status/{messageId}` continues to return the authorized command status record.

**Given** existing `CommandStatusController` and gateway integration tests
**When** the correlation fallback is retired
**Then** `CommandStatusController` no longer depends on `ICommandCorrelationIndex` for status resolution
**And** direct GET negative tests prove correlation-ID lookup fails closed beside a valid `MessageId` positive control
**And** affected callers, migration guidance, and the NFR12 classification (SemVer / deprecation impact) are documented in the story spec and `docs/reference/command-api.md`.

**Current reconciliation (2026-11-29):** Backlog. Added by `sprint-change-proposal-2026-11-29-readiness-decisions.md` per owner decision on PRD §12 `OR21`.
```

*(Also update Epic 2 Story set range in Epic List from `2.1–2.19` to `2.1–2.20`.)*

---

#### P-6 · Epic 3 — Add Story 3.24

**Add Story 3.24 immediately after Story 3.23 (`L3467`):**
```markdown

### Story 3.24: Replace MediatR Pipeline In EventStore Server And Gateway

As a platform maintainer,
I want `MediatR` (`15.0.0`, RPL-1.5 / commercial license) removed from `Hexalith.EventStore`, `Hexalith.EventStore.Gateway`, and `Hexalith.EventStore.Server` and replaced with a lightweight EventStore-owned request pipeline,
So that EventStore's MIT-licensed release packages carry no RPL-1.5 or commercial license obligation.

**Requirements coverage:** Primary OR30; supports NFR11, NFR12; coordinated with Story 3.18 (`G-COMPAT`).

**Architecture constraints:** Preserve the exact command/query pipeline ordering (`LoggingBehavior` → `ValidationBehavior` → `AuthorizationBehavior` → `RouteCatalogEligibilityBehavior` → handler) and all structured logging, validation, authorization, and error semantics. No third-party mediator replacement with non-permissive licensing is introduced.

**Dependencies:** None to start implementation; NFR12 SemVer-major public-surface classification coordinated with Story 3.18 before release publication; optional `Hexalith.Builds` catalog cleanup if no other module depends on `MediatR`.

**Acceptance Criteria:**

**Given** `src/Hexalith.EventStore`, `src/Hexalith.EventStore.Gateway`, and `src/Hexalith.EventStore.Server`
**When** the MediatR replacement is complete
**Then** `SubmitCommand`, `SubmitQuery`, `SubmitCommandHandler`, `SubmitQueryHandler`, the four pipeline behaviors, and `CommandsController`/`QueriesController`/`ReplayController` use an EventStore-owned typed request/pipeline abstraction
**And** no `<PackageReference Include="MediatR" />` or `"LuckyPennySoftware.MediatR.License"` entry remains in EventStore source or release packages (`tools/release-packages.json`)
**And** restored `project.assets.json` for all 14 release packages contains zero `MediatR` or `MediatR.Contracts` references.

**Given** existing `Server.Tests`, `Gateway`/`EventStore` pipeline tests, and `Contracts.Tests`
**When** the Release build and suites execute
**Then** pipeline ordering, authorization short-circuiting, validation, route-catalog eligibility, and structured logging tests pass with zero warnings and zero regressions
**And** the removal of `MediatR` interfaces from public `Server` and `Gateway` types is explicitly classified under NFR12 (SemVer-major breaking change) with migration notes for Story 3.18.

**Current reconciliation (2026-11-29):** Backlog. Added by `sprint-change-proposal-2026-11-29-readiness-decisions.md` per owner disposition on PRD §12 `OR30`.
```

*(Also update Epic 3 Story set range in Epic List `L410` from `3.1–3.23` to `3.1–3.24` and note Story 3.24 owns OR30.)*

---

#### P-7 · Epic 4 — Reconcile Story 4.6 & Story 4.16

**Story 4.6 (`L3755`) OLD:**
```markdown
**Current reconciliation:** Story 4.6 is awaiting operator approval, not backlog and not done (reconciled 2026-09-08, correct-course OR3). The renegotiated successor `spec-dapr-global-event-ordering-v2.md` is complete at review loop 5, but `spec-4-6` records `approval_state: absent` and `implementation_authorized: false` with three outstanding operator actions: bind every architecture-owner approval to the exact committed successor identity, commission the successor's section 7 production-provider and topology evidence, and only then authorize a separately reviewed implementation story. `sprint-status.yaml` recorded this row `done` between commit 8d6f7dac and 2026-09-08; that row has been corrected to `awaiting-operator`. The existing frozen `spec-dapr-global-event-ordering.md` remains completed authority for the single global allocator until the successor is approved, and cannot be edited or superseded through implementation convenience.
```

**Story 4.6 NEW:**
```markdown
**Current reconciliation (2026-11-29):** Done for planning-only specification renegotiation (`sprint-change-proposal-2026-11-29-readiness-decisions.md`). `spec-4-6-global-position-sharding-spec-renegotiation-2.md` records `jpiquot`'s `2026-10-31` planning approval of `spec-dapr-global-event-ordering-v2.md` (normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`) and passing local mechanics (`34/34`). Frozen `spec-dapr-global-event-ordering.md` (v1 single global allocator) remains the sole runtime authority; Section 7 empirical production-provider qualification and v2 sharded-allocator runtime implementation are explicitly deferred post-MVP per PRD §9.2 and require a separate implementation story.
```

**Story 4.16 (append after `L4314`):**
```markdown

**Current reconciliation (2026-11-29):** Backlog (Major architecture amendment pending). Per `sprint-change-proposal-2026-11-29-readiness-decisions.md`, the owner superseded 2026-11-25 Decision D1 (Path A / Dapr 1.20 RC wait) and selected **Path C1 (PostgreSQL storage-level immutability trigger + `StateRevision` CAS + 5.6/5.7 DB role isolation under an AD-34 PostgreSQL profile exception)**, retiring the in-`daprd` HMAC verifier requirement. Routed to `bmad-architecture` to formally amend `AD-5`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml`, after which Story 4.16's intent and `AC1–AC11` will be updated for implementation. `G-APPEND` remains `FAIL/BLOCKED`.
```

*(Also update Epic 4 Story set summary `L420` to note Path C1 selection pending `bmad-architecture` amendment.)*

---

#### P-8 · Epic 6 — Reconcile Story 6.7

**Story 6.7 (`L5658`) OLD:**
```markdown
**October 7 assignment.** Story 6.7 entered the backlog as the NFR18 owner required by OR6. The November 20 tracker and the [story spec](tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-aot-and-trimming-posture-reference-plan.md) record the reference and build guard as done. The posture owner must attest the revised page or reopen the story. The Epic 6 planning owner reconciles acceptance after that decision.
```

**Story 6.7 NEW:**
```markdown
**Current reconciliation (2026-11-29):** Done and attested. Story 6.7 delivered `docs/reference/aot-and-trimming-posture.md` and `AotTrimmingPostureTests` (8/8 passing; `ReleasePackageManifestTests` 127/127 passing). On `2026-11-29`, the owner (`Administrator` / `jpiquot`) recorded `single-maintainer-attested` review of the current page bytes at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` (`sprint-change-proposal-2026-11-29-readiness-decisions.md`), closing PRD §12 `OR6`, `G-NFR18`, and Epic 6 retrospective items 5 and 6.
```

---

### 4.3 PRD (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`)

#### P-9 · PRD §6.4, §7, §11.4, and §12 Updates

1. **`§6.4` (`L331`):** Update Story 4.16 sentence to reflect the `2026-11-29` pivot to Path C1 (PostgreSQL storage-level trigger + `StateRevision` + 5.6/5.7 DB role isolation under an AD-34 PostgreSQL profile exception, pending `bmad-architecture` amendment) and note FR24's successor specification was approved (`Story 4.6 done` for planning-only renegotiation; v2 runtime implementation remains post-MVP §9.2).
2. **`NFR18` (`L422`):** Replace *"OR6 tracks owner review of the current page."* with *"OR6 and G-NFR18 closed `2026-11-29` (`single-maintainer-attested` at SHA-256 `99395b0a…`)."*
3. **`§11.4` `G-STATUS-ID` (`L736`):**
   - **Current result:** Change **`IN REVIEW.`** → **`DONE (generated slice; endpoint-wide retirement scheduled in Story 2.20).`** Story 2.15 closed `done` on `2026-11-29`; Story 2.20 owns retiring the gateway GET correlation fallback under NFR12 (`OR21`).
4. **`§11.4` `G-APPEND` (`L737`):**
   - Update required evidence & waiver columns to reflect **Path C1 (2026-11-29)**: for Phase 4 MVP, write-once enforcement and revision CAS are scoped to the supported **PostgreSQL production profile** via an AD-34 infrastructure exception (PL/pgSQL storage trigger + `AggregateMetadata.StateRevision` + 5.6/5.7 DB role isolation, retiring the in-`daprd` HMAC verifier). Any additional backing store must supply equivalent store-level enforcement before being admitted as a supported write profile. `G-APPEND` remains **FAIL/BLOCKED** pending `bmad-architecture` amendment and Story 4.16 + Platform passing prevention/falsification proof.
5. **`§11.4` `G-NFR18` (`L746`):**
   - **Current result:** Change **`FAIL/BLOCKED.`** → **`PASS (single-maintainer-attested, 2026-11-29).`** Owner re-reviewed `docs/reference/aot-and-trimming-posture.md` at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` alongside passing `AotTrimmingPostureTests` (8/8) and `ReleasePackageManifestTests` (127/127). Closes `OR6`.
6. **`§12` `OR4` (`L767`):** Record `2026-11-29` supersession of 2026-11-25 Path A (Dapr 1.20 RC wait) in favor of **Path C1** (PostgreSQL storage-level immutability trigger + `StateRevision` CAS + 5.6/5.7 DB role isolation under AD-34 PostgreSQL profile exception), routed to `bmad-architecture` for AD-5/AD-26/AD-34 amendment and Story 4.16 execution. Still **Blocking** until implemented and proven.
7. **`§12` `OR6` (`L777`):** Change **`Blocking.`** → **`Resolved (2026-11-29).`** Owner (`Administrator` / `jpiquot`) attested `docs/reference/aot-and-trimming-posture.md` at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` (`single-maintainer-attested`); Story 6.7 and `G-NFR18` closed; Epic 6 planning record reconciled.
8. **`§12` `OR21` (`L790`):** Update to record: Story 2.15 (generated `Location` slice) closed `done` on `2026-11-29`; owner selected **retiring** the gateway `GET /api/v1/commands/status/{messageId}` correlation fallback under NFR12, assigned to backlog **Story 2.20**.
9. **`§12` `OR30` (`L799`):** Update to record owner's `2026-11-29` license disposition: **Replace `MediatR` (`15.0.0`, RPL-1.5 / commercial)** in `Hexalith.EventStore`, `Gateway`, and `Server` before the next release via backlog **Story 3.24**, classifying the public-surface removal under NFR12 (Story 3.18 / SemVer major).

---

### 4.4 Architecture (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`)

#### P-10 · Implementation Status Alignment + `bmad-architecture` Escalation for Path C1

1. **Direct status-table alignment (`L597`, `L602`, `L615`):**
   - `MediatR license posture` (`L597`): Record `2026-11-29` owner disposition — replace `MediatR` in Host/Gateway/Server via Story `3.24` before release (NFR12 SemVer-major coordinated with Story `3.18`).
   - `Command-status identity` (`L602`): Story `2.15` closed `done` (`2026-11-29`); owner decided to retire direct gateway GET correlation fallback via Story `2.20`.
   - `Native AOT and trimming posture` (`L615`): `OR6` and `G-NFR18` closed `2026-11-29` (`single-maintainer-attested` at SHA-256 `99395b0a…`).
2. **Major Handoff to `bmad-architecture` (AD-5, AD-26, AD-34, `dapr-infrastructure-exceptions.yaml`, and `L612`):**
   - Do **not** edit the normative text of `AD-5`, `AD-26`, or `AD-34` ad-hoc in this course-correction pass.
   - Route to `bmad-architecture` (System Architect) to formally codify **Path C1**:
     - Amend `AD-5` (`Append race (NFR7 class (c))`) to permit PostgreSQL storage-level trigger + `AggregateMetadata.StateRevision` CAS + DB role isolation alongside `IActorStateManager`, retiring the in-`daprd` HMAC verifier requirement.
     - Register the PostgreSQL write-once storage trigger exception in `docs/architecture/dapr-infrastructure-exceptions.yaml` under `AD-34` (recording: missing Dapr actor mandatory create-once/revision guarantee, PostgreSQL trigger owned by DBA/migration role, zero application SQL or DB credentials in EventStore C#, review/removal trigger = future upstream Dapr mandatory actor conflict-protection release).
     - Bind the trigger contract and DB role separation into `AD-26` (PostgreSQL production profile) and update `L612`.

---

### 4.5 Tracker & Deferred Work

#### P-11 · Sprint Tracker (`_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`)

| Key | Old | New | Note |
| --- | --- | --- | --- |
| `2-15-messageid-only-command-status-identity` | `review` | `done` | Closed 2026-11-29 (generated slice verified; custom 9.2 seal retired). |
| `2-20-retire-gateway-command-status-correlation-fallback` | *(absent)* | `backlog` | Added under `epic-2` for OR21 gateway GET fallback retirement. |
| `3-24-replace-mediatr-pipeline-in-eventstore-server-and-gateway` | *(absent)* | `backlog` | Added under `epic-3` for OR30 MediatR removal. |
| `4-6-global-position-sharding-spec-renegotiation` | `awaiting-operator` | `done` | Closed 2026-11-29 for planning-only spec approval (2026-10-31); v1 stays runtime authority; v2 implementation post-MVP. |
| `4-16-append-write-once-conformance-through-enforced-envelope` | `backlog` | `backlog` | Comment updated: Path C1 selected 2026-11-29; routed to `bmad-architecture`. |
| `epic-6-retro-item-5-reattest-aot-posture` | `open` | `done` | Closed 2026-11-29 (`single-maintainer-attested` at `99395b0a…`). |
| `epic-6-retro-item-6-reconcile-story-6-7-planning` | `open` | `done` | Closed 2026-11-29 (reconciled across `epics.md`, `prd.md`, `spec-6-7`). |

#### P-12 · Deferred Work Ledger (`_bmad-output/implementation-artifacts/deferred-work.md`)
- Entry `L6827–6831` (gateway correlation-index fallback): note scheduled retirement in **Story `2.20`**.
- Entry `L6990–6993` (Story 2.15 completion writer G-STATUS-ID assurance): mark `status: superseded 2026-11-29` per `sprint-change-proposal-2026-11-29.md` (custom Phase 4 completion writer/seal retired).

---

## 5. Implementation Handoff

### 5.1 Scope Classification & Routing

- **Minor / Moderate Scope (`P-1`–`P-3`, `P-5`–`P-9`, `P-10` status rows, `P-11`–`P-12`):** Routed to **Product Owner / Developer** for immediate application upon approval of this proposal.
- **Major Scope (`P-4` follow-on & `P-10` Path C1 AD amendments):** Routed to **System Architect (`bmad-architecture`)** to amend `AD-5`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml`, followed by **Developer (`bmad-build`)** to update Story `4.16` intent/ACs and execute Path C1 with Platform.

### 5.2 Handoff Responsibilities

| Role / Skill | Responsibilities |
| --- | --- |
| **Product Owner / Developer (this session, after approval)** | Apply `P-1`–`P-12` across `prd.md`, `epics.md`, `architecture.md` (status rows only), owning specs, `sprint-status.yaml`, and `deferred-work.md`; validate `sprint_plan.py validate` and `git diff --check`. |
| **System Architect (`/bmad-architecture`)** | Amend `AD-5`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml` for Story `4.16` Path C1 (PostgreSQL trigger + `StateRevision` + DB role separation); also address remaining Concern #1 items (AD-28/AD-24 & AD-36 owner assignment). |
| **Developer (`/bmad-build`)** | Execute Story `2.20` (gateway GET correlation fallback retirement), Story `3.24` (MediatR replacement), and Story `4.16` (Path C1 `StateRevision` + Platform PostgreSQL trigger & race/falsification tests after architecture amendment). |
| **Platform Maintainer** | Provision the DBA/migration-owned PostgreSQL trigger on Dapr's `state` table and separate `eventstore` (DML-only) / `eventstore-admin` (read-only) roles for Stories `5.6`/`5.7` and `4.16`. |

### 5.3 Success Criteria

1. Proposal approved explicitly by `Administrator`.
2. `OR6` / `G-NFR18` closed `PASS` (`single-maintainer-attested` at `99395b0a…`); Stories `4.6` and `2.15` closed `done`; Stories `2.20` and `3.24` tracked in `epics.md` and `sprint-status.yaml`; `sprint_plan.py validate` passes cleanly.
3. `bmad-architecture` amends `AD-5`, `AD-26`, `AD-34`, and `dapr-infrastructure-exceptions.yaml` for Path C1 before Story `4.16` implementation starts.
4. No remaining unowned or undecided items in Readiness Concern #2.
