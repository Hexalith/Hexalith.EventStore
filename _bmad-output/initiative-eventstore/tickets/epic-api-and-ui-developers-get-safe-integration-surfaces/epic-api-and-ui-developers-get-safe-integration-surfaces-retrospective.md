---
epic: epic-api-and-ui-developers-get-safe-integration-surfaces
title: API and UI Developers Get Safe Integration Surfaces — retrospective
---

# Retrospective

## Source: epic-2-retro-2026-07-07.md

# Epic 2 Retrospective: External Integration Surfaces

Project: eventstore
Date: 2026-07-07
Facilitator: Amelia (Developer)
Project Lead: Administrator
Status: completed
Document type: Retrospective analysis

## Facilitation Notes

Amelia (Developer): "This retrospective was generated from project artifacts after Administrator requested `$bmad-retrospective epic 2`. The synthesis is evidence-based: sprint status, story records, PRD, architecture, Epic 2 context, Epic 1 retrospective, and the deferred-work ledger."

John (Product Manager): "No blame. Epic 2 touched public integration surfaces, so the right question is which platform controls held and which controls still need stronger gates."

Winston (System Architect): "The architecture survived contact with implementation. The review pressure mostly clarified support-safe boundaries, generated-host ownership, and metadata evidence."

Murat (Test Architect): "The strongest improvement was the move from source-string checks toward runtime generated-controller proof and real SignalR backplane evidence."

## Inputs Reviewed

- `_bmad-output/implementation-artifacts/sprint-status.yaml`
- `_bmad-output/planning-artifacts/epics.md`
- `_bmad-output/planning-artifacts/prd.md`
- `_bmad-output/planning-artifacts/architecture.md`
- `_bmad-output/implementation-artifacts/epic-2-context.md`
- Story records for 2.1 through 2.5
- `_bmad-output/implementation-artifacts/epic-1-retro-2026-07-07.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/project-context.md` and referenced project-context facts

## Epic Summary

Epic 2 delivered the external integration surface: explicit REST contract metadata, a hardened generated REST controller generator, dedicated Sample and Tenants generated API hosts, and scoped metadata-rich projection notifications.

Sprint status shows all five Epic 2 stories marked `done`:

- 2.1 REST Contract Seam For Command And Query Messages
- 2.2 REST API Generator Discovery And Controller Emission
- 2.3 Sample External API Host Proof
- 2.4 Tenants External API Host Adoption
- 2.5 Scoped Metadata-Rich Projection Notifications

The retrospective marks `epic-2-retrospective` as `done`.

## What Went Well

- The contract seam became explicit and scoped. `RestApiAttribute.Tag` and `RestRouteAttribute.ApiScope` normalization reduced accidental referenced-contract exposure.
- Generated REST controllers now have much stronger support-safety behavior around ETags, `Retry-After`, ProblemDetails, warning codes, validation errors, metadata headers, and documented status normalization.
- The Sample proof validated the intended host split: `Sample.Api` owns generated controllers, while the domain service and Blazor UI stay out of generated REST hosting.
- The Tenants proof exercised the harder case: source-mode AppHost wiring, generated Tenants API auth, system tenant scope, command/query identities, UI boundary guardrails, and package/source-mode validation.
- Story 2.5 preserved signal-only compatibility while adding scoped detail delivery, bounded metadata, DAPR direct/pubsub paths, reusable SignalR client APIs, and Redis backplane proof through the real client.
- Review findings were converted into tests repeatedly. The strongest examples were generated-controller runtime tests, authenticated in-process host tests, DAPR ACL parsing tests, and SignalR backplane evidence.

## Challenges And Growth Areas

- Generated REST support-safety was much larger than the initial story framing implied. Story 2.2 needed repeated review passes before HTTP status, ETag, retry, and ProblemDetails semantics were defensible.
- Generated API proof still lacks the reusable DAPR/Aspire smoke preflight promised by previous retrospectives. Sample and Tenants proofs are strong at compile, host, controller, auth, and handler-chain levels, but not at live generated API topology level.
- Some generator hardening remains outside Epic 2 scope: request-size limits, command status `Location` policy, `ArgumentException` problem text, invalid binding diagnostics, invalid tenant-source metadata, command rejection extension forwarding, and broader route/JSON-name diagnostics.
- External API host status-location semantics are unresolved. Generated command responses point to `/api/v1/commands/status/{id}`, but dedicated external API hosts do not necessarily expose that route directly.
- DAPR outbound routing headers need a clear replacement policy. Sample handlers currently append `dapr-app-id` and `dapr-api-token` rather than replacing conflicting values.
- One SignalR gap remains: raw hub leave calls validate scoped suffixes but not projection type or tenant id before group removal.

Amelia (Developer): "The common pattern is not that the implementation was careless. The common pattern is that generated public surfaces need adversarial tests for every protocol field they emit."

Winston (System Architect): "Generated code is product code. If it emits HTTP behavior, it owns the same safety burden as handwritten controllers."

Murat (Test Architect): "And the proof has to hit the compiled host where possible. Mock-only evidence would have missed several of these findings."

## Review Pattern Synthesis

- Story 2.1 applied 5 review patches and deferred 3 generator-hardening items.
- Story 2.2 applied repeated support-safety patches and still recommends an independent follow-up review in the deferred ledger.
- Story 2.3 expanded from compiled controller invocation into authenticated `WebApplicationFactory` proof, typed gateway handler-chain tests, AppHost guardrails, DAPR ACL parsing, and boundary scans. It still recommends an independent follow-up review in the deferred ledger.
- Story 2.4 patched a high-impact auth configuration issue for the root `tenants-api` topology, then added focused Tenants generated-route and guardrail coverage.
- Story 2.5 patched compatibility, metadata bounds, default interface behavior, scoped validation, immutable metadata, reconnect behavior, and real reusable-client backplane proof.

The review-driven patch rate remains high. That is a signal to keep story specs narrow, require generated runtime proof earlier, and preserve review budget for public protocols.

## Previous Retro Follow-Through

Epic 1 committed six action items.

Completed:

- Story 1.4 domain-event marker atomicity and payload-identity findings were converted into deferred-work entries.
- Tenants transitional host composition and package/source-mode validation were carried into Epic 2. Story 2.4 explicitly covered source-mode topology, package-mode Release build, Debug source-mode build, generated API host isolation, and Tenants compatibility constraints.

Still open or not fully resolved:

- Handler/projection route provenance remains incomplete. Architecture now states the gateway metadata flow, but deferred work still records route-provenance and production freshness gaps.
- Story 1.7 still has an open follow-up-review disposition entry.
- Health endpoint anonymous-access contract remains open.
- The generated API DAPR/Aspire smoke preflight remains open and was not closed by the Sample or Tenants generated API proofs.

John (Product Manager): "Two Epic 1 actions made it into Epic 2 execution. Four still need explicit closure instead of quiet carryover."

Amelia (Developer): "Agreed. The carryover items are now visible in sprint status and deferred work, so the next step is deliberate disposition."

## Next Epic Preview

Epic 3 is `Release And Repository Reliability`. It builds directly on Epic 2 lessons:

- Story 3.1 re-tiers live-sidecar tests. Epic 2 proved that deterministic host/controller tests are useful, but live generated API and sidecar proof still need a separate lane.
- Story 3.2 hardens DAPR ETag timeout for integration conditions. Story 2.5 added ETag-before-broadcast behavior and real backplane evidence, so timeout/fail-open behavior matters for reliable test interpretation.
- Story 3.3 moves and verifies `references/` submodule layout. Epic 2 touched Tenants source-mode topology and reinforced the root-declared submodule boundary.
- Story 3.5 validates Debug source references and Release package references. Story 2.4 already showed that source/package-mode posture must be explicit for Tenants and Gateway dependencies.
- Story 3.6 makes release packaging manifest-driven. Epic 2 generated API host proofs should not leak submodule packages or source-mode assumptions into release output.

No PRD-level change is required for Epic 3. The existing Epic 3 plan already targets the reliability issues Epic 2 surfaced. The preparation risk is execution detail: Epic 3 stories should carry the generated API smoke preflight, package/source-mode validation, and integration evidence rules explicitly.

## Readiness Assessment

Testing and quality:

- Story records report passing focused tests and Release builds for the completed Epic 2 stories.
- Story 2.5 includes Tier 3 Redis backplane proof evidence for scoped SignalR detail delivery.
- This retrospective did not rerun product test suites. It performed artifact-level validation and relied on recorded story verification.

Deployment:

- No production deployment evidence was found in the retrospective inputs.

Stakeholder acceptance:

- No separate stakeholder acceptance artifact was found.

Technical health:

- The external integration architecture is consistent: generated REST belongs in external API hosts, generated controllers delegate through the gateway, UI hosts consume client libraries, and projection notifications are freshness hints.
- Deferred work remains material and should be queued deliberately, especially around generated API hardening and live generated API smoke proof.

Unresolved blockers:

- None block closing Epic 2 from a story-tracking perspective.
- Several items should shape Epic 3 and the REST generator hardening backlog before more external generated API hosts are accepted.

## Action Items

1. Resolve the open follow-up review recommendations for Story 2.2 and Story 2.3 or record deliberate acceptance decisions.
   Owner: Amelia (Developer)
   Completion gate: `deferred-work.md` no longer has open follow-up-review-only entries for Story 2.2 or Story 2.3.

2. Scope REST generator hardening from the Epic 2 deferred entries into a backlog item or implementation story.
   Owner: Winston (System Architect)
   Completion gate: request-size limits, status `Location`, safe query argument problem text, invalid binding diagnostics, invalid tenant-source handling, and command rejection extension policy have named target artifacts.

3. Define the external generated API command-status `Location` policy.
   Owner: Winston (System Architect)
   Completion gate: generated API hosts either expose/proxy the command-status route intentionally or generated controllers emit a host-appropriate status URI with tests.

4. Close the reusable DAPR/Aspire generated API smoke preflight action.
   Owner: Amelia (Developer)
   Completion gate: the preflight reports generated API endpoints, DAPR sidecar readiness, placement/scheduler readiness, and support-safe failure details.

5. Decide and enforce the outbound DAPR routing-header replacement policy for generated API host clients.
   Owner: Amelia (Developer)
   Completion gate: handlers replace or reject conflicting `dapr-app-id` and `dapr-api-token` headers consistently, with focused tests.

6. Patch or explicitly schedule the raw SignalR hub leave validation gap.
   Owner: Amelia (Developer)
   Completion gate: raw leave calls validate projection type and tenant id using the same safe group rules as join calls, or the gap is assigned to a named backlog item.

7. Reconcile gateway metadata provenance before any UI or generated API claims production-backed current/stale projection evidence.
   Owner: Winston (System Architect)
   Completion gate: route provenance and freshness metadata behavior are documented or implemented so generated headers are not mistaken for fabricated projection proof.

## Preparation For Epic 3

- Carry the generated API smoke preflight into the live-sidecar re-tiering work.
- Keep package-mode and source-mode validation explicit for Tenants, Gateway, and external API host dependencies.
- Treat release/package validation as persisted-evidence work: package inventories, metadata, and dependency mode must be inspected, not inferred from green builds alone.
- Isolate disruptive integration tests from shared Aspire topology fixtures so reliability stories do not corrupt unrelated test evidence.
- Keep DAPR ACL, AppHost resource names, sidecar arguments, and launch settings in the same story slices when topology changes.

## Significant Discoveries

No significant discovery requires rewriting Epic 3. Epic 2 confirmed the current architecture:

- Generated REST controllers belong in dedicated external API hosts.
- The gateway remains the command/query policy boundary.
- Query and projection evidence must flow as platform metadata.
- Projection notifications are bounded freshness hints, not success proof.

The notable discovery is process-related: generated public protocols need runtime generated-host proof and adversarial support-safety review as first-class acceptance criteria, not after-the-fact hardening.

## Closing Notes

Amelia (Developer): "Epic 2 achieved its core outcome: external APIs are generated into the right hosts, UI hosts stayed out of controller ownership, and real-time projection detail became scoped and bounded."

Paige (Technical Writer): "The authoring guidance now needs to keep saying the quiet part clearly: generated REST is external integration infrastructure, not UI-host convenience code."

Murat (Test Architect): "The next quality bar is live topology proof for generated API hosts, separated from deterministic release gates."

Winston (System Architect): "Epic 3 should not change the architecture direction. It should make the release and repository machinery strong enough to preserve it."
