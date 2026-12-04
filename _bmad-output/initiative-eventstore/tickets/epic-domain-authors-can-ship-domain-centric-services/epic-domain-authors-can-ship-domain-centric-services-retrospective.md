---
epic: epic-domain-authors-can-ship-domain-centric-services
title: Domain Authors Can Ship Domain-Centric Services — retrospective
---

# Retrospective

## Source: epic-1-retro-2026-07-07.md

# Epic 1 Retrospective: Domain Author Self-Service Platform

Project: eventstore
Date: 2026-07-07
Facilitator: Amelia (Developer)
Project Lead: Administrator
Status: completed
Document type: Retrospective analysis

## Facilitation Notes

Amelia (Developer): "This retrospective was generated from project artifacts after Administrator requested `$bmad-retrospective epic 1`. The synthesis is evidence-based: sprint status, story/spec records, PRD, architecture, Epic 1 context, the deferred-work ledger, and the historical Story 1.4 artifact from git history."

John (Product Manager): "No blame. The useful question is which system behaviors helped us finish Epic 1 and which ones still need guardrails before Epic 2 builds on them."

Winston (System Architect): "Epic 1 changed the platform substrate. The review findings are not noise; they show where the seams became real enough to expose edge cases."

Murat (Test Architect): "The strongest signal is that the team repeatedly turned review findings into targeted regression tests and persisted-evidence expectations."

## Inputs Reviewed

- `_bmad-output/implementation-artifacts/sprint-status.yaml`
- `_bmad-output/planning-artifacts/epics.md`
- `_bmad-output/planning-artifacts/prd.md`
- `_bmad-output/planning-artifacts/architecture.md`
- `_bmad-output/implementation-artifacts/epic-1-context.md`
- Story records for 1.1, 1.2, 1.3, 1.5, 1.6, 1.6 follow-up, and 1.7 in the current artifact tree
- Historical Story 1.4 artifact from git history, because HEAD intentionally removed `_bmad-output/implementation-artifacts/spec-1-4-projection-and-domain-event-consumer-seams.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/project-context.md` and referenced project-context facts

## Epic Summary

Epic 1 made EventStore domain modules more domain-centric. The platform now owns or hardens the canonical DomainService host, domain query routing, metadata propagation, generic read-model and cursor seams, projection and domain-event consumer seams, domain observability/Aspire defaults, Sample/Tenants adoption proof, and package/authoring guardrails.

Sprint status shows all seven Epic 1 stories marked `done`:

- 1.1 Canonical Domain-Service SDK Host
- 1.2 Domain Query Handler Routing
- 1.3 Generic Read Models And Query Cursors
- 1.4 Projection And Domain Event Consumer Seams
- 1.5 Domain Module Hosting Observability
- 1.6 Sample And Tenants Domain-Centric Adoption
- 1.7 DomainService Packaging And Guardrails

The retrospective also normalized the Epic 1 tracker state to `done` because all story keys are complete.

## What Went Well

- The canonical two-call DomainService host contract became test-proven instead of just documented.
- Query metadata moved from aspirational documentation to an end-to-end platform path: `QueryResult` through gateway/client metadata.
- Read-model and cursor work stayed additive and preserved public compatibility after review found constructor and deconstruction regressions.
- Projection and domain-event consumer seams gained marker-backed idempotency, support-safe validation, DAPR endpoint mapping tests, and explicit limits around handler atomicity.
- Observability moved into platform conventions: domain diagnostics registration, keyed lookup, state-store health checks, and DAPR app-health wiring.
- Sample became the clean minimal reference; Tenants became the realistic proof while preserving a documented transitional `/project` exception.
- Package and authoring governance became enforceable through manifest tests, guardrail tests, and active documentation alignment.

## Challenges And Growth Areas

- Several stories were oversized. Story 1.2, 1.3, 1.4, and 1.7 needed substantial review-driven rework because they touched public contracts, metadata semantics, or governance scans.
- Compatibility preservation was easy to under-specify. Reviews caught lost binary/source shapes, constructor naming drift, deconstruction shape drift, and metadata precedence contradictions.
- Fail-closed behavior needed repeated tightening: unknown freshness, invalid cursors, oversized cursors, stale cache freshness, DAPR marker release, and health endpoint policy all produced findings.
- Lightweight source scans are useful but brittle. Story 1.7 required multiple hardening passes and still has deferred gaps around cross-file/computed route values and broad Tenants host wiring.
- Tenants remains a transitional proof, not a fully clean domain module. It validates the platform path, but it still carries documented host composition exceptions.
- One story artifact was removed from HEAD after completion. Git history preserved Story 1.4 evidence, but current artifact discovery is less straightforward than the workflow expects.

## Review Pattern Synthesis

Every substantial Epic 1 story benefited from senior review:

- Story 1.1: method-aware route assertions and `/project` preservation behavior were tightened.
- Story 1.2: public query contract compatibility, freshness enforcement, cache-hit metadata, ETag precedence, and overflow-safe staleness checks were patched.
- Story 1.3: cursor handling, support-safe invalid-cursor responses, public compatibility, log redaction, and projection actor cursor rejection were hardened.
- Story 1.4: marker semantics, ULID validation, release behavior, skip completion, and DAPR marker tradeoffs were patched.
- Story 1.5: handler-only domain discovery, keyed diagnostics, ULID test data, blank-domain telemetry safety, and metric-side evidence were patched.
- Story 1.6: Tenants health response safety, root config binding tests, SDK query dispatch coverage, and source/package verification posture were improved.
- Story 1.7: manifest governance and domain-module guardrails required repeated hardening across package evaluation, state access detection, route parsing, string/comment handling, and project-shape checks.

Amelia (Developer): "The pattern is clear: review was not ceremony. It caught real contract, safety, and evidence gaps."

Winston (System Architect): "The lesson is to plan guardrail work as product work. Regex scans and package manifest tests are code paths with edge cases."

Murat (Test Architect): "The strongest stories ended with targeted regression tests for the exact review finding, not only a broad green build."

## Previous Retro Follow-Through

There is no previous numbered epic retrospective for Epic 0. This is the first numbered-epic retrospective in the current sprint-status sequence.

The earlier Epic D retrospective still matters as background. Its open action item for a DAPR/Aspire smoke preflight for generated API proofs remains relevant to Epic 2.

## Next Epic Preview

Epic 2 is `External Integration Surfaces`. It depends directly on Epic 1:

- Generated REST controllers must use the gateway/client metadata path created in Story 1.2 and extended in Story 1.3.
- Sample and Tenants external API proofs depend on the domain-centric host and package boundaries proven in Stories 1.1, 1.6, and 1.7.
- Generated API metadata and UI freshness behavior must not invent projection-confirmed truth outside `QueryResponseMetadata`.
- Interactive UI hosts must stay client-library consumers and must not host generated or hand-written per-message controllers.

Preparation gaps before Epic 2 proof work:

- Route provenance is still needed so the gateway can know whether projection ETags apply to handler-backed query responses.
- The generated API smoke preflight from the prior retro remains open.
- Tenants package-mode and Gateway posture is documented/tracked, but the Tenants proof still needs careful package/source-mode validation.
- Generated REST story specs should carry forward invalid cursor, 304, route/body mismatch, RBAC, and safe problem-details evidence from the deferred ledger.

## Significant Discoveries

No PRD-level direction change is required. Epic 1 confirmed the architecture rather than overturning it.

Story-level reconciliation is recommended before Epic 2 implementation:

- Story 2.2 should explicitly account for route provenance before generated APIs treat gateway ETags as projection evidence.
- Story 2.3 and Story 2.4 should require the generated API smoke preflight before accepting live proof blockers.
- Story 2.4 should preserve the Tenants transitional `/project` exception and package/source-mode caveats until those are resolved by a scoped story.

## Readiness Assessment

Testing and quality:

- Story records report Release builds and focused test suites passing for the completed Epic 1 stories.
- The retrospective did not rerun product test suites; it relied on recorded story verification and performed only artifact-level validation.
- Story 1.7 still has an explicit deferred follow-up review recommendation in `deferred-work.md`.

Deployment:

- No production deployment evidence was found in the retrospective inputs.

Stakeholder acceptance:

- No separate stakeholder acceptance artifact was found.

Technical health:

- The core Epic 1 platform direction is solid.
- Deferred work is real and should be treated as queued engineering risk, not forgotten notes.

Unresolved blockers:

- None block marking the Epic 1 retrospective complete.
- Several items should block or shape specific Epic 2 proof acceptance until resolved or explicitly accepted.

## Action Items

1. Write an explicit handler/projection route-provenance contract before generated REST or UI code treats gateway ETags as projection-backed evidence.
   Owner: Winston (System Architect)
   Completion criteria: Epic 2 metadata-dependent stories cite the contract or explicitly avoid projection-backed ETag claims for handler routes.

2. Resolve the open follow-up review recommendation for Story 1.7 guardrails or record a deliberate acceptance decision.
   Owner: Amelia (Developer)
   Completion criteria: `deferred-work.md` no longer has an open follow-up-review-only item for Story 1.7.
   Resolved 2026-07-07 (sprint-change-proposal-2026-07-07-story-1-7-followup-review-disposition): a terminating follow-up review pass was run — deliverable green (guardrail 25/25, manifest 8/8), all findings the already-deferred regex-scan-completeness class. `deferred-work.md` DW-1 marked accepted and `spec-1-7` `followup_review_recommended` cleared, so no open follow-up-review-only item remains for Story 1.7. Completion criterion met.

3. Convert the Story 1.4 domain-event marker atomicity and payload-identity misconfiguration findings into scoped backlog or implementation items.
   Owner: Amelia (Developer)
   Completion criteria: each finding has a named target artifact, acceptance criteria, or explicit accepted-risk note.

4. Define the health endpoint anonymous-access contract before any global fallback authorization policy is introduced.
   Owner: Winston (System Architect)
   Completion criteria: health endpoint authorization behavior is documented and test-covered for DAPR app-health probes.

5. Close the existing generated API DAPR/Aspire smoke preflight action before accepting Sample or Tenants generated API live proof blockers.
   Owner: Amelia (Developer)
   Completion criteria: the preflight reports sidecar/app readiness and support-safe failure details for generated API proof runs.

6. Carry Tenants transitional host composition and package/source-mode validation into Epic 2 story specs.
   Owner: John (Product Manager)
   Completion criteria: Epic 2 Tenants stories name the transitional exceptions, validation commands, and package-mode expectations instead of assuming a clean domain-only host.

## Preparation For Epic 2

- Reconcile Story 2.2, 2.3, and 2.4 specs against Epic 1 deferred work before implementation starts.
- Keep generated controllers as gateway facades; they must not call MediatR, domain dispatchers, DAPR actors, state stores, projection actors, or query handlers directly.
- Require support-safe tests for invalid cursor, gateway failure, RBAC/forbidden, `304`, route/body mismatch, and metadata header omission when metadata is absent.
- Preserve UI-host separation: generated REST belongs in external API hosts; interactive UI hosts use EventStore client libraries.
- Keep package-reference mode evidence explicit for external API host proofs.

## Critical Path

- Route provenance contract for metadata-dependent generated REST behavior.
- Generated API smoke preflight.
- Story 1.7 follow-up-review disposition.
- Tenants package/source-mode validation notes in Epic 2 specs.

## Closing Notes

Amelia (Developer): "Epic 1 achieved the platform turn it set out to make: domain modules can be much closer to domain-only, and platform seams now carry real tests and guardrails."

Paige (Technical Writer): "The documentation and project-context updates matter here because the domain-centric model is a rule future agents will follow, not only a code change."

Murat (Test Architect): "The next quality bar is simple: generated API proof stories need real metadata and sidecar evidence, not just successful compile or mocked headers."

Winston (System Architect): "The architecture is still right. The next step is carrying these residual risks into Epic 2 specs instead of rediscovering them during review."
