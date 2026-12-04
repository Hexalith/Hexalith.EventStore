# Architecture Reconciliation

## Current authority — 2026-11-29

The [final architecture spine](../architecture-eventstore/architecture-eventstore.md) governs AD-1 through AD-36.
Its SHA-256 for this adoption is `08589f38a6c1e9493a3e715261fafe72e4b005841ff076effef6e6a3fc97ded4`.
AD-26 adopts the production target. Production qualification still requires the canonical
Platform profile, exact runtime and deployment evidence, green CI and maintainer approval.

| Decision | Current handoff |
| --- | --- |
| AD-5, AD-26 and AD-34 | Story 4.16 implements and proves Path C1 against the Platform-owned PostgreSQL trigger. Stories 5.6/5.7 supply per-app isolation and role separation. Story 3.17 inventories paths and consumes exact qualification, Story 3.21 binds the qualified runtime and broker, Story 7.22 supplies restore evidence, and Story 3.19 binds the canonical profile. |
| AD-24 and AD-28 | Story 5.7 owns the actor context and internal-proof signing contract. Story 7.6 owns credential provisioning grants and rotation with Platform and Security. The in-`daprd` erasure verifier was retired under Path C1. |
| AD-35 | The Hexalith.McpCli adoption decision governs CLI/MCP ownership and requires owner-approved retirement of legacy surfaces. |
| AD-36 and AD-26 | Stories 5.5/5.11 own the workload-issuer and bootstrap-consumption contract. Platform and Security provision the issuer and scoped credentials through Stories 5.7, 7.6 and 3.19. |

The readiness assessment records a planning-only pass. The latest Story 4.16 epic reconciliation
records the completed amendment. Its summary and older dependency and acceptance text still
carry superseded upstream requirements. Use the finalized spine and owning story for execution.
[Story 4.16 Path C1 contract](../tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md)

The sections below preserve the September 2026 assessment and evidence limits as historical
traceability. Use the finalized spine and current story specs for implementation and promotion.

## September Decision Dispositions

| Decision | Reconciled implementation-spec consequence | Upstream disposition |
| --- | --- | --- |
| AD-1 | CQRS, DDD, event sourcing, and DAPR remain the platform paradigm; Aspire is a local seed and only a ratified, proven production profile can govern production. Planning or story status never authorizes release, deployment, consumer removal, or positive `v3.94.1` closure. | Compatible; narrow any spec that treats AppHost, local DAPR, or lifecycle status as production proof. |
| AD-2 | Domain modules keep behavior and contracts only; reusable hosting, routing, persistence, health, and telemetry stay in EventStore packages. | Compatible with Epic 1. |
| AD-3 | The gateway remains the command/query policy edge; only named tenant-authorized support-safe read adapters may inspect platform operational state. | Supersedes absolute “no direct state reads” wording; mutations and generic-key access remain forbidden. |
| AD-4 | Generated REST remains confined to dedicated external API hosts using `IEventStoreGatewayClient`. | Compatible with Epic 2. |
| AD-5 | Every production aggregate mutation or side effect requires a nonempty idempotency key, successful AD-25 admission, and the current nonzero fence. | Epic 4 must cover all protected paths; optional or null-key execution is Development compatibility only. |
| AD-6 | Aggregate sequence, nonzero global position, persisted `MessageId`, and exact duplicate reply remain stable. | Compatible with Epic 4; provider write-once remains unproven. |
| AD-7 | MVP erasure is only typed, scoped, idempotent, read-back-proven projection model/checkpoint removal. | Story 1.14 keeps its identity and evidence but must never claim AD-30 or GDPR completion. |
| AD-8 | Delivery is at-least-once/unordered, projection success is evidence-backed, and terminal rejection is acknowledged only after AD-31 durable capture. | Story 7.1 requires an AD-31 sink and explicit unknown/no-handler policy. |
| AD-9 | AppHost, YAML, catalogs, app IDs, scopes, ACLs, resiliency, topics, tests, and operator docs change together. | Stories 5.6-5.9 must add AD-26 and AD-33 fingerprints and reject stale deployment prose. |
| AD-10 | Authorization stays application-layer and current; telemetry and support output exclude protected data; the shared exact JWT contract governs every binding host. | PRD NFR1/NFR3 align; Story 5.3 must use the final NFR3 contract. |
| AD-11 | Packages and the sole current `eventstore` image remain manifest/release-identity governed; the inventory stays at 14 until Story 8.8 atomically proves the 16-package set, and successful or failed published tags are immutable. | `eventstore-operations` needs its own immutable release identity before AD-31 production use; no correction may repoint or delete a failed tag. |
| AD-12 | High-risk closure requires persisted, topology, security, restart, and immutable release evidence. | Compatible; environment failure remains unproven rather than passed. |
| AD-13 | Snapshot, projection-cost/sequence, and upcaster changes remain spec-first. | Compatible with Epic 6; an approved spec is authority to start, not delivery evidence. |
| AD-14 | Query payload and platform metadata remain separate; only projection-backed routes may assert authoritative freshness. | Compatible with query/provenance specs. |
| AD-15 | `ProjectionVersion` is an optional persisted, bounded, route-scoped opaque equality token, never ordered progress. | Supersedes specs that derive progress from the token or ETag. |
| AD-16 | Every HTTP host installs an authenticated `FallbackPolicy`; only `/health`, `/alive`, and `/ready` are explicitly anonymous. | Direct conflict: Story 5.3 says it does not introduce a fallback policy; epic and implementation spec must be amended before closure. |
| AD-17 | Generated `202` responses emit an absolute gateway-authoritative status location or none; `MessageId` alone selects status. | Compatible with Story 2.9; correlation remains diagnostic only. |
| AD-18 | One outbound handler replaces DAPR control-plane headers from trusted configuration and is registered last so it is innermost. Every sidecar-routed client explicitly chains `AddEventStoreDaprServiceInvocation`; current omission is fail-open. | Story 2.10 remains valid but needs structural host scans for missing or per-host routing handlers and does not satisfy inbound AD-28 authentication. |
| AD-19 | `ProjectionDispatchResponse` v2 and `ProjectionDispatchOutcome` are the cross-service carrier; normalized route/checkpoint state is server-owned and persisted. | Supersedes the Phase 4 SPEC’s former public `ProjectionDispatchResult` Version 1 wording; Story 1.17’s identity stays stable. |
| AD-20 | Rebuild pages are transport units; staged output must equal canonical replay and failure keeps the last complete live model. | Focused rebuild SPEC remains valid with AD-26/27/28/32/33 production constraints added. |
| AD-21 | The existing Admin UI remains the sole EventStore UI; dependency versions come from the Builds catalog. | Supersedes the stale FrontComposer `4.1.1` literal; do not freeze the current `4.4.0` rendering as authority either. |
| AD-22 | Consumer removal requires an unchanged content-bound parity packet and separate authenticated Consumer-owner receipt. | Compatible; story status or EventStore approval never grants removal. |
| AD-23 | EventStore owns the optional shared payload engine; domains own legal policy and operators own key custody. | Compatible with Epic 8; AD-30 owns full erasure workflow semantics. |
| AD-24 | OpenBao is the production DAPR secret store; app-token rollout and digest-key retirement are coupled to cataloged consumer acknowledgement and zero references. | Story 7.6 must validate the shared AD-25/AD-33 catalog generation before retiring keys. |
| AD-25 | Admission retains one tenant/digest authority and consumes the idempotency facet of the AD-33 catalog envelope. Stories 4.14-4.15 produce only the EventStore source-side platform packet; Folders owns canonical OQ8 evidence and closure. | Stories 4.9-4.15 keep their identities; any separate idempotency catalog is superseded, and EventStore completion grants no Folders closure, package/pin, release, or migration authority. |
| AD-26 | The self-managed Kubernetes/PostgreSQL v1/durable-broker/OpenBao profile is a provisional assumption, not an adopted or delivered production decision. Redis is Development/test only and Cosmos is a non-authorizing alternative. | PRD/architecture owner ratification or replacement is required before epic implementation ownership can authorize profile work. Story 4.14 remains OQ8 correctness evidence. |
| AD-27 | `Contracts` owns one lowercase tenant grammar; every boundary requires one explicit request tenant and matching `eventstore:tenant` grant; public `system` and inferred wildcard scope are rejected. | Epic update required for Stories 5.2, 5.10, 7.2, and every tenant-facing boundary. Story 5.10’s internal `system`/global-admin wording is superseded by the distinct cataloged platform namespace. |
| AD-28 | Every non-Development DAPR app endpoint validates `dapr-api-token` against startup `APP_API_TOKEN`; this authenticates the channel, not caller claims. | Direct conflict: Story 5.5 permits alternate workload credentials as substitutes. Amend Story 5.5 and affected domain/projection endpoint specs. |
| AD-29 | Admin mutations preserve authenticated operator identity or exact bounded delegation and use one resumable mutation/audit state machine. | Epic update required for Story 7.3 and every Admin mutation consumer; generic actor strings or separate best-effort audit are insufficient. |
| AD-30 | Domain legal policy owns a stable full-erasure workflow; EventStore executes fenced phases and reports every storage/copy/legal-hold facet separately. | Story 7.15 must be amended or followed by post-MVP implementation stories. No PRD change is needed unless full erasure moves into the MVP. |
| AD-31 | `Hexalith.EventStore.Operations` owns durable poison capture/replay under `eventstore-operations` but is non-production until all topology, release, auth, audit, tenant, target, catalog, and capture gates pass. | Epic update required for Story 7.1; split Operations wiring/release from subscriber semantics if one story would become oversized. |
| AD-32 | `Contracts` owns `X-Correlation-ID` with the exact 1-128 ASCII alphanumeric/hyphen grammar; only the first public boundary mints and downstream hops never remint. | Epic update required for Story 5.4 and downstream integration/Admin stories; reject invalid internal replacements and never use correlation for status. |
| AD-33 | One retained-byte routing/idempotency catalog binds gateway, admission, domain, projection, AppHost, and ACL topology through prepare/ready/commit activation. | Epic update required. Story 1.17’s projection catalog is only one facet and cannot claim unified production routing. |

## Existing Implementation-Spec Overlays

The following historical spec identities and evidence remain intact. Their listed claims are
superseded only for future implementation, completion, readiness, or production authority.

| Existing implementation spec | Governing overlay | Required disposition |
| --- | --- | --- |
| `spec-phase1-security-hardening.md` | AD-10 and AD-27 supersede Production symmetric-key break glass, first-tenant narrowing, and unscoped/global-Admin tenant bypass. | Preserve its historical security evidence; Stories 5.2, 5.3, and 5.10 or focused successors must own the stricter contracts. |
| `spec-5-2-admin-endpoint-authorization-and-tenant-filters.md` | AD-27 rejects omitted-tenant narrowing and unscoped Admin access; every boundary requires one explicit canonical request tenant and matching grant. | Retain role, denial, and request-limit evidence; add a focused tenant-contract migration without rewriting the completed file. |
| `spec-5-3-production-authentication-guards-and-secret-stripping.md` | Its final Production symmetric-key posture aligns with AD-10, but explicit probe anonymity does not satisfy AD-16’s mandatory authenticated `FallbackPolicy` on every HTTP host. | Amend Story 5.3 ownership or add a successor before AD-16 closure. |
| `spec-1-1-canonical-domain-service-sdk-host.md` | Its route inventory does not prove AD-28 app-channel authentication or AD-33 catalog authorization; `/` is not an AD-16 anonymous exception. | Add a DomainService SDK successor covering shared middleware, route metadata, catalog/ACL authorization, and exact anonymous-route inventory. |
| `spec-1-2-domain-query-handler-routing.md` | Its local handler registry and operational index remain valid Development evidence, but do not prove AD-27 tenant handling, AD-32 downstream correlation, or AD-33 activated routing. | Preserve query-metadata evidence and add unified-catalog consumption and identity propagation as a separate slice. |
| `spec-4-11-admission-state-machine-and-current-fence-enforcement.md`, `spec-4-12-expiry-compaction-and-tombstone-retention.md`, and `spec-4-13-legacy-admission-migration-and-fail-closed-reconciliation.md` | AD-25 now consumes the AD-33 idempotency facet and common root generation; the existing mechanics contain no catalog binding. | Keep their state-machine evidence; add catalog load, activation, drift, and retirement-reference proof without relabeling the completed specs. |
| `spec-4-14-oq8-multi-host-production-evidence.md` and `spec-4-15-oq8-platform-closure-and-handoff.md` | Their PostgreSQL evidence is OQ8 correctness and EventStore source-side handoff only; it is not AD-26 production-profile authority, Folders closure, release, pin, or migration authority. | Narrow epic claims, preserve both identities, and add AD-26/AD-33 profile and catalog gates after owner disposition. |
| `spec-1-9-read-model-and-projection-checkpoint-erasure.md` | Its erasure remains the AD-7 projection operation. AD-27 through AD-30 additionally require canonical tenant, app-channel authentication, preserved human/service attribution, and separately phased full-erasure semantics. | Preserve the projection-removal evidence; give full erasure a separately authorized post-MVP workflow and successor stories. |
| `spec-5-4-admin-surface-safety-hygiene.md` | Confirmation and presentation safety do not implement AD-29 delegation/audit phases, AD-31 capture-before-ack, or AD-32 first-boundary correlation semantics. | Keep the completed safety evidence; assign the three missing contracts to focused successor specs. |

No focused `spec-5-5`, `spec-7-1`, or `spec-7-3` artifact and no unified AD-33 catalog
implementation spec currently exists. The epic update must create focused successors with new
identities rather than repurposing a completed historical spec.

## September Conflicts Requiring Upstream Updates

### PRD

FR1-FR37 and NFR1-NFR19 can contain all AD-1 through AD-33 consequences, NFR1/NFR3 already match
amended AD-16/AD-10, and full erasure remains post-MVP. The current architecture nevertheless
records AD-26 as an assumption because the production actor-state provider and profile have not
been accepted. A PRD/architecture decision plus PRD maintenance is required before readiness can
pass:

- close OR14 by accepting, replacing, or explicitly deferring the AD-26 production target, binding
  the resulting architecture identity, and only then regenerating epic input digests;
- define “production-path” evidence in NFR7/NFR16 through AD-26 so Redis and isolated
  `oq8-postgresql-v1` evidence cannot be mistaken for full production-profile authority;
- include the new AD-26 through AD-33 ownership rows in the FR/NFR-to-epic drift guard required by
  OR8 and the clause-level exit accounting required by OR7/OR17.

If AD-30 full erasure is promoted from the existing post-MVP backlog into Phase 4 MVP, FR35, the
MVP scope, NFR ownership, success metrics, and legal-policy authority require a substantive PRD
change first. This reconciliation does not make that promotion.

### Epics and implementation specs

An epic update is required before the next readiness pass. `epics.md` records zero references to
AD-26 through AD-33. Its currently edited frontmatter hashes match the present PRD and architecture
bytes, but OR14 forbids that hash-only refresh until substantive reconciliation and renewed approval
occur. Preserve every existing story and spec identity; add focused successor stories when amending
a completed story would imply new delivery evidence.

Minimum corrections:

1. Amend Story 5.3 for mandatory `FallbackPolicy` and remove any Production symmetric-key
   break-glass allowance; amend Story 5.5 to require the exact AD-28 app-channel protocol.
2. After AD-26 is ratified or replaced, give the resulting production profile one owner spanning
   Stories 5.6-5.9 and 7.6-7.9, or add a focused successor; narrow Story 4.14 and every Redis lane to
   the claim actually proven.
3. Give AD-27 one Contracts implementation and migration owner, then update Stories 5.2, 5.10,
   7.2, REST, SignalR, admission, and Admin boundaries to consume it.
4. Amend Story 7.3 for AD-29 delegation and resumable audit phases; amend Story 7.1 for the AD-31
   Operations sink, capture-before-ack, release/topology gates, and cataloged skip outcomes.
5. Reconcile Story 1.14 and Story 7.15 with the AD-7/AD-30 phase boundary without changing their
   identities or retroactively claiming full erasure.
6. Amend Story 5.4 and downstream client/host stories for AD-32 first-boundary versus downstream
   behavior.
7. Add an AD-33 unified-catalog slice spanning Contracts, gateway, admission, projection, AppHost,
   deployment ACLs, activation, rollback, and drift evidence; do not relabel Story 1.17’s
   projection-only catalog as complete coverage.

The owning PRD/epic workflows must perform those upstream edits. This spec update reports and
contains the conflicts but does not mutate the PRD, epics, story files, sprint tracker, code,
deployment assets, or external systems.
