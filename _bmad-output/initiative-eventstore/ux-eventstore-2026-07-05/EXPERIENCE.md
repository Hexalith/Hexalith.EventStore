---
name: Hexalith.EventStore Admin
status: final
created: 2026-07-05
updated: 2026-11-29
reviewed_repository_revision: c60503c13069fde13f329f2166ff39c90c3661c4
sources:
  - docs/brownfield/architecture.md
  - _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/archive-v6/epics.md
  - _bmad-output/initiative-eventstore/prd-eventstore-2026-07-05/validation-report.md
  - https://fluentui-blazor-v5.azurewebsites.net/
---

# Hexalith.EventStore Admin — Experience Spine

> **Current McpCli disposition (Story 5.11 candidate):** Remote Admin A1–A4 are confidential-UI-only under adopted AD-23; local Admin A5–A8 are withdrawn from the public migration target. No generic Admin contract or transport is required or admitted. EventStore and platform/operator maintainers retain Admin G1–G6, G4 route/scope, token/URL safety fixes, human authorization, bounded behavior, audit and persisted-effect proof before removal.


## Foundation

The product is a responsive operations web app inside the Hexalith module shell. The UI system is `Hexalith.FrontComposer.Shell` plus `Hexalith.FrontComposer.Contracts.UI`, with Blazor Fluent UI V5. `DESIGN.md` is the visual identity reference; this spine owns information architecture, behavior, states, interactions, accessibility, localization, and journeys.

This is a brownfield target contract. Stories 7.4, 7.5, 7.14, 7.19, and 7.20 remain backlog; the current UI contains partial legacy behavior. Neither this spine nor its `status: final` value claims that the target is implemented or that implementation, release, deployment, migration, or readiness is authorized.

### Runtime and presentation identities

| Concern | Binding | Rule |
|---|---|---|
| Project and assembly | `src/Hexalith.EventStore.Admin.UI` / `Hexalith.EventStore.Admin.UI` | Evolve in place; no second UI executable or duplicate page implementation. |
| Admin API/service | `eventstore-admin` | Separate typed Admin service boundary; never confuse with UI identity. |
| UI service/resource/DAPR/container | `eventstore-admin-ui` | Retained across AppHost, deployment, and container publishing. |
| FrontComposer module | `event-store-admin` | Exactly one host-level module registration. |
| Visible label | **Event Store Admin** | Remains selected for every tab and deep link. |
| UI dependencies | `Hexalith.FrontComposer.Shell`, `Hexalith.FrontComposer.Contracts.UI`, Blazor Fluent UI V5 | Resolve the FrontComposer pair as one compatible Builds-catalog family in source and package modes; do not freeze a local version. |

### Source authority

Authority flows one way: the PRD defines product intent and current readiness state; architecture defines system decisions; epics define implementation slices and acceptance responsibility; and the brownfield architecture records observed legacy scope. The bound PRD validation report records its 2026-09-10 baseline's `Poor` / `Reject` verdict. Its findings are historical snapshot evidence and do not override the current PRD, architecture, or epics. This update did not rerun that validation. The official Fluent V5 documentation defines upstream component behavior. `ux.md`, this folder's `index.md`, mocks, review files, and this update's [current-source reconciliation](reconcile-current-sources-2026-10-07.md) are downstream handoffs or evidence, not upstream authority.

| Reviewed source | Exact input SHA-256 captured on 2026-10-07 |
|---|---|
| `docs/brownfield/architecture.md` | `3cddf6eb593fb28d90b8dd9d54562cb28bb4ea2a4f5f15c6a51b77f06bf5a0a3` |
| `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md` | `d5632ba71c838ba7f0b8ca61a24889cb21edb4506531e823d8c0dfb12b7e6ae6` |
| `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` | `7fd805a871883a7594b9df89c9146b1e84a42a86ddab5d6ca500fbe13387fc09` |
| `_bmad-output/initiative-eventstore/archive-v6/epics.md` | `0697679b32390edf4d8719e5e1423e8dcbd77d01c6fc7ba50f2d754e11d1565f` |
| `_bmad-output/initiative-eventstore/prd-eventstore-2026-07-05/validation-report.md` | `e50d939cc701d9484ce0d23ebcab68a6b76f143ee7f0cd9ebc2d2c1fe9169575` |

The reviewed source-snapshot base `c60503c13069fde13f329f2166ff39c90c3661c4` and the digests above are retained as historical October 7 observation records. As of 2026-11-29, PRD implementation readiness is `CONCERNS` (superseding the historical 2026-10-06 `blocked` / `reject` verdict), architecture remains `draft` pending AD-26 ratification under OR14, and Story 9.3 / custom `G-BASELINE` drift tooling is retired per [sprint-change-proposal-2026-11-29.md](../sprint-change-proposal-2026-11-29.md); planning alignment is maintained via standard BMAD planning reviews, GitHub PRs, and maintainer approval.

The [owner-approved 2026-11-09 planning alignment](../sprint-change-proposal-2026-11-09-readiness-recovery.md) updates the security and route handoffs only. The October 7 source-snapshot revision and hashes above remain historical observations; this is no new full-source UX validation or baseline approval.

### Client and credential boundary

Admin UI remains a typed-client consumer. A request made for an authenticated human forwards that human's bearer or approved bounded delegation through the platform handler and carries no workload assertion. Mixed credential kinds fail before work; a workload credential never grants human-policy authority. Authentication failure clears protected state and offers only configured recovery with a safe same-origin canonical return route. JWT/profile conformance belongs to Story 5.11; the UI does not invent a credential protocol.

PRD NFR1 permits explicitly enumerated, data-free static framework assets and authentication-protocol callbacks on interactive UI hosts, each pinned `AllowAnonymous` and covered by endpoint-metadata tests; authenticated fallback remains fail closed. These exceptions expose no tenant, operational, or user data and do not create an anonymous Admin dashboard. PRD §9.2 excludes interactive UI hosts from the canonical MVP production profile until human login exists; interactive OIDC remains backlog in Story 7.16. AD-16 now reflects this exception class; exact UI-host inventories, real-host conformance and human login remain pending, as recorded under **Handoff Boundaries**.

`Hexalith.McpCli` is the sole target Hexalith-owned CLI/MCP surface under AD-35. EventStore keeps Admin semantics and server-side checks, while its legacy Admin CLI/MCP packages remain migration sources until approved replacement or withdrawal and parity evidence permit removal. This ownership change does not replace the Admin UI typed client or create a new UI control.

### Finalization decisions

- The live `/types` catalog, including `events`, `commands`, and `aggregates` inner tabs, stays under Streams & Events. Story 7.14's route-manifest acceptance now includes `/types` and its existing inner-tab/default policy; implementation and tests remain pending, without a second route implementation.
- The UX does not invent a numeric freshness horizon. Story 7.5 must bind the authoritative horizon and clock basis from the typed contract or configuration before dependent mutations can become available.
- Recovery mutation affordances exist only when the specific capability is delivered and the active environment has passed its required readiness, topology, authorization, audit, and evidence gates. Otherwise they are hidden or presented as read-only unavailable context; route or DTO presence is not delivery evidence.
- Restore and import remain hidden; Stories 7.4 and 7.14 own removal or honest migration of legacy affordances. Backup and compaction retain their existing read-only routes. Story 7.22's production restore contract creates no restore UI.
- Create Tenant is a gated **Operation dialog** within the existing `/tenants` surface, as required by Story 5.10. It is actionable only when provisioning is delivered, environment-ready, authorized, and auditable; reserved-name validation never proves a platform resource exists.

## Information Architecture

The host exposes one `event-store-admin` module. Its dashboard owns ten ordered tabs and all detail routes.

| Dashboard tab | Canonical child/deep-link routes | Purpose | Visual coverage |
|---|---|---|---|
| Overview | `/` | Authorized health summary, activity, freshness, and recent evidence | Mocked: `mockups/dashboard-overview.html` |
| Commands | `/commands` | Command lifecycle, accepted versus terminal evidence, and investigation | Mocked: `mockups/command-investigation.html` |
| Streams & Events | `/streams`, `/streams/{tenant}/{domain}/{aggregate}`, `/events`, `/types` | Stream/event evidence, protected outcomes, and type catalog; `/types` has matching Story 7.14 route-manifest acceptance; implementation remains pending | Spine-only |
| Projections | `/projections` | Operational status, authoritative lifecycle, lag, freshness, and rebuild evidence | Spine-only |
| Tenants & Access | `/tenants` | Tenant-visible access state, gated Create Tenant, and role mutation | Spine-only |
| Topology | `/dapr`, `/dapr/actors`, `/dapr/pubsub`, `/dapr/resiliency`, `/dapr/health-history`, `/services` | DAPR/service operations, safe catalog readiness, and approved release identity where supplied | Spine-only |
| Storage & Snapshots | `/storage`, `/snapshots` | Storage and implemented snapshot evidence without implying open runtime work is complete | Spine-only |
| Recovery | `/health`, `/health/dead-letters`, `/consistency` | Health, dead letters, poison handling, consistency, and conditionally available safe recovery | Spine-only |
| Deferred & Backlog | `/backups`, `/compaction` | Honest read-only unavailable-capability disposition | Spine-only |
| Settings | `/settings` | Implemented environment-safe preferences and role-visible settings | Spine-only |

The external Sample and Tenants UIs remain separate module dashboards. Sample demonstrates accepted submission without false completion; Tenants demonstrates projection-confirmed outcomes.

Restore and import remain hidden under the existing deferred policy. Create Tenant uses the existing Tenants & Access page and **Operation dialog**; it adds no route, tab, host entry, or separate component family.

### Canonical routing contract

The router is the source of truth. On arrival, it selects the owning module, tab, inner view, and bounded filters. Activating a tab navigates to that tab's canonical root URL. Back, forward, reload, and bookmarks replay router state; tabs never maintain a competing navigation state.

| Route | Owning tab/view | Allowed route state | Failure behavior |
|---|---|---|---|
| `/` | Overview | Authorized environment/tenant context | Unavailable shell shows bounded recovery; no false selected child view. |
| `/commands` | Commands | Allow-listed safe filters and opaque paging | Malformed filter is rejected inline; denied scope reveals no result existence. |
| `/streams` | Streams & Events / streams | Safe tenant/domain filters and opaque paging | Cross-tenant or malformed scope fails closed. |
| `/streams/{tenant}/{domain}/{aggregate}` | Streams & Events / stream detail | Typed, encoded path identities; tenant is explicit canonical lowercase, 1–64 characters; no raw payload in URL | Invalid, reserved `system`, wildcard, or conflicting tenant input fails closed before routing; denial does not confirm the stream. |
| `/events` | Streams & Events / events | Allow-listed safe filters and opaque paging | Invalid filter performs no query. |
| `/types` | Streams & Events / Type Catalog | `tab=events`, `tab=commands`, or `tab=aggregates`; omitted means the catalog default | Unknown tab falls back to the catalog default with a bounded notice. Story 7.14 owns the pending manifest implementation and validation. |
| `/projections` | Projections | Safe status/filter state; opaque paging | Missing authoritative provenance renders `Unknown`. |
| `/tenants` | Tenants & Access | Exactly one explicit canonical lowercase tenant filter where tenant scope is required; gated Create Tenant and role change | Missing, duplicate, conflicting, invalid, reserved `system`, or wildcard tenant input fails before lookup; Create Tenant gives associated inline validation and focuses tenant ID without submission or existence disclosure. |
| `/dapr` | Topology / summary | Safe activated route/idempotency catalog generation and readiness may render; no raw catalog bytes, configuration, digest, key, fence, token, or secret state | Unavailable, partial, mismatched, unknown, corrupt, or ambiguous activation is not empty, healthy, or ready. |
| `/dapr/actors` | Topology / actors | Allow-listed safe filters | Denied actor data is omitted without counts. |
| `/dapr/pubsub` | Topology / pub/sub | Allow-listed safe filters | Broker internals and credentials never render. |
| `/dapr/resiliency` | Topology / resiliency | Allow-listed safe filters | Raw configuration never renders. |
| `/dapr/health-history` | Topology / health history | Bounded time/filter state | Deferred history uses the canonical unavailable state. |
| `/services` | Topology / services | Allow-listed safe filters | Internal endpoints and claims never render. |
| `/storage` | Storage & Snapshots / storage | Safe filters and opaque paging | Unknown cost/storage evidence is labelled, never inferred. |
| `/snapshots` | Storage & Snapshots / snapshots | Implemented read evidence only | Open snapshot work is unavailable, not simulated. |
| `/health` | Recovery / health | Authorized safe health scope | API health semantics remain distinct from authenticated UI state. |
| `/health/dead-letters` | Recovery / dead letters | Safe canonical tenant/domain filters and opaque paging; mutations require delivered and environment-ready recovery evidence | Denied scope reveals no count or age; absent readiness keeps actions hidden or read-only unavailable. |
| `/consistency` | Recovery / consistency | Implemented read checks only | Unsupported mutation remains absent. |
| `/backups` | Deferred & Backlog / backup | Read-only tracking context | Exact unavailable state; no form, job, progress, or accepted result. |
| `/compaction` | Deferred & Backlog / compaction | Read-only tracking context | Exact unavailable state; no form, job, progress, or accepted result. |
| `/settings` | Settings | Implemented preferences only | Stale or revoked scope disables save with an associated reason. |

AD-27 binds every tenant-bearing route, filter, dialog, and request to exactly one explicit tenant normalized to lowercase using 1–64 characters and `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Whitespace and invalid characters are not trimmed or repaired. Missing, duplicate, conflicting, invalid, reserved `system`, and wildcard-inferred tenant values fail before routing, state access, autocomplete, or existence disclosure. Internal cataloged platform scope is not a selectable managed tenant.

Story 7.14 must eventually supply the machine-validated route manifest, exact parameter policy, redirects, and single-owner implementation. Its acceptance list now includes the live `/types` route and the inner-tab/default policy above; manifest implementation and tests remain pending. The current tenant/domain navigator becomes a Streams & Events filter/drill-in; **Topology** is reserved for DAPR and service operations.

The eleven journeys below cover the information architecture: every tab has a journey or is a named waypoint with an explicit action boundary, and the Sample and Tenants consumer surfaces retain separate journeys. The PRD's UI-facing UJ3 and UJ4 keep their exact names and roles. UJ1 SDK adoption, UJ2 generated API hosting, and UJ5 release/consumer-removal authorization are non-UI journeys governed by their source contracts; they do not add Admin screens.

Component health under `/services` belongs to Topology. The aggregate health summary at `/health`, dead letters, and consistency belong to Recovery; shared health presentation never creates competing route ownership.

Story 7.14 aligns the brownfield shell title **Hexalith EventStore Admin** to the canonical **Event Store Admin** label and keeps breadcrumbs route-derived within the single module. Story 7.20 guards the development role switcher as local-only diagnostic behavior or retires it, and removes the wide-screen warning because triage and safe simple recovery remain usable below 960 CSS pixels.

## Voice and Tone

Microcopy is direct, complete, localizable, and evidence-specific. Brand posture lives in `DESIGN.md`.

| Do | Don't |
|---|---|
| “Command accepted. Waiting for authoritative evidence.” | “Command completed.” after HTTP `202` |
| “Outcome unknown—do not resubmit. Refresh status.” | “Try again.” after a timeout |
| “Projection evidence is stale.” | “Something went wrong.” |
| “Unavailable in this release.” | “Coming soon!” |
| “Access cannot be confirmed for this scope.” | “No data found.” after denial |
| “Protected value could not be read. Reason: malformed.” | A generic “redacted” label for every typed outcome |
| “This idempotency key has expired. Do not retry with it.” | Echoing the key, digest, or fence value |
| “Runtime routing evidence cannot be verified. No action was taken.” | “Retry” for unknown, corrupt, or ambiguous catalog/fence evidence |
| “Tenant ID is reserved. Choose another ID.” | Confirming whether a reserved tenant or platform resource exists |

These are canonical English resource strings. Visible labels and announcements are localized; typed state IDs, reason codes, and contract identifiers retain their exact values.

## Evidence and Mutation Contract

### Authoritative evidence fields

The typed facet and outcome contracts in Story 7.5 must represent these concepts. Until they do, the UI renders `Unknown` and disables dependent mutations; pages never infer missing values.

| Evidence concept | Required behavior |
|---|---|
| Provenance | Exact contract identity: `ProjectionBacked`, `HandlerComputed`, or `Unknown`. Only `ProjectionBacked` permits a concrete projection lifecycle. |
| Lifecycle | `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, or `LocalOnly`; missing, invalid, expired, handler-computed, or provenance-mismatched evidence renders the UX fallback `Unknown`. |
| Evidence source | Names the authoritative typed facet/producer, not a UI calculation. Operational projection status remains distinct from consumer projection lifecycle. |
| Observed at | Source observation time shown in the operator's locale/time zone. |
| Last refresh | Client retrieval time, kept distinct from observation time. |
| Freshness horizon | Supplied by the authoritative contract/configuration and evaluated on its declared clock basis. No local numeric horizon is invented. |
| Clock basis | Names the time basis used to evaluate expiry and skew. |
| Projection version | Optional bounded opaque equality token, compared only within the same tenant/domain/projection/read-model lineage. Never parse, order, increment, or present it as schema, event position, or progress. |
| Per-route projection outcome | For every configured route, show route-safe identity, checkpoint, and exactly one of `advanced`, `not advanced`, `retry`, or `failure`. Partial fan-out is never aggregate success. |
| Activated catalog readiness | Show only a safe activated route/idempotency catalog generation and readiness class. Raw configuration, retained bytes, catalog/idempotency digests, signatures, keys, fences, and secret references do not render. |
| Terminal command evidence | Names authoritative terminal state and source. `Completed` remains distinct from a later projection-confirmed read-model outcome when the operation requires both. |
| Stable operation/audit identity | Enables status refresh and audit agreement without resubmission; must be support-safe. |

`MessageId` is the sole command-status lookup key. Its `Contracts` declaration selects exactly one grammar: v2 requires exactly 26 uppercase Crockford Base32 ULID characters, successful ULID parsing, and byte-identical canonical round-trip text; explicitly declared v1 permits 1–128 ASCII alphanumeric/hyphen characters with no edge hyphen and preserves the bytes. The UI never chooses or falls back between grammars, normalizes a message ID, substitutes `CorrelationId`, or validates either identity as a GUID. Missing, invalid-for-version, or ambiguous identity fails inline before transport.

`CorrelationId` is an opaque diagnostic trace key shown only when authorized and support-safe. AD-32's public `X-Correlation-ID` accepts 1–128 ASCII alphanumeric/hyphen characters or is minted once at the first public boundary, then propagated unchanged; it is never ULID/GUID-parsed or used as status identity. Applicable mutation views also carry a bounded request ID. The typed Admin client owns status transport. An absolute gateway-authored `Location` may be omitted when no valid target exists; the UI never synthesizes, repairs, or derives one from an identifier or external-host route.

FR4/NFR8 own projection provenance and lifecycle. FR36 owns consumer parity closure and does not define lifecycle. ETags, cursors, cache hits, response age, SignalR, elapsed time, and locally computed data are opaque or advisory and never prove currentness, version, or completion. `LocalOnly` never confirms success.

### Notification failure behavior

`Direct` is the default and currently sole production-eligible projection-notification mode. Pub/sub or multi-replica fan-out requires separate production-profile approval and bound provenance; mode availability is source authority, not a Settings choice. Lost, duplicated, reordered, acknowledged, or absent notifications prove neither freshness nor completion. Reconnect and group rejoin refetch typed evidence while preserving view context.

Notification detail metadata obeys the `Contracts` ceilings of 16 entries and 2,048 total UTF-8 bytes of keys plus values; configuration may lower them. Discarded, invalid, over-limit, or overflow metadata never renders or becomes evidence. Coalesce signals into bounded refetch; a failed refetch leaves stale or unavailable state and a manual status path. No credential-bearing callback is replayed by the UI.

### Mutation progression

1. Verify that the mutation is delivered for the exact route and has passed the active environment's required readiness, topology, authorization, audit, and evidence gates. If not, expose no runnable control: hide it or show read-only “Unavailable in this release.” context.
2. Validate bounded input and current authorized scope. Invalid, oversized, duplicated, conflicting, reserved-tenant, or over-limit input performs no call and is not echoed.
3. Open the **Operation dialog** and freeze its displayed context.
4. Revalidate the authenticated human subject, service principal and bounded delegation when applicable, role, environment, canonical tenant, target, authoritative pre-state, freshness, reason, credential issuer/expiry, request/correlation/message IDs, effect, risk, blast radius, reversibility, and expected evidence on submit.
5. Persist or verify the fail-closed audit `prepare` intent before effect. If audit intent or current authority is unavailable, ambiguous, or rejected, perform no mutation.
6. Any mismatch, expiry, revocation, conflict, unknown/corrupt/ambiguous catalog or fence evidence, or expired idempotency outcome stops submission, clears protected transient input, cancels background retry, and returns focus to the changed fact or stable initiator. Raw keys, digests, fences, credentials, and claims never render.
7. Submit once through the typed client as the `effect` phase; show `Accepted`, then `EvidencePending`.
8. Bind the authoritative operation result and safe audit disposition in `commit`. If the effect may have occurred but commit evidence is incomplete, enter `recovery` with status-only refresh; never repeat the effect blindly.
9. **Refresh status** queries the same stable operation identity. It never replays the mutation.
10. Show route-specific success only when all authoritative terminal, projection-route, and audit evidence required by that route agrees.
11. A timeout or ambiguous transport result produces the persistent message “Outcome unknown—do not resubmit. Refresh status.”
12. **Retry mutation** appears only after authoritative, retryable terminal non-success and a renewed readiness/scope/audit check; expired idempotency and unknown/corrupt/ambiguous catalog or fence outcomes never offer blind retry.

### Projection fan-out and erasure claims

- Projection dispatch exposes each configured route and its own checkpoint plus `advanced`, `not advanced`, `retry`, or `failure` result. A summary may say “partial” or “not confirmed,” but cannot say success while any required route is not proven advanced.
- Projection read-model/checkpoint removal reports only that bounded projection removal. It does not mean source events, broker history, payload keys, backups, restore points, caches, exports, replicas, legal holds, or audit records were erased.
- A future full/GDPR erasure view reports logical, projection, cryptographic, broker, backup, restore-point, cache, export, replica, and legal-hold facets separately. It cannot show overall completion while any required facet is pending, unknown, or failed.

### Evolution and ambiguous-save outcomes

Streams & Events, Type Catalog, and diagnostic views show stored events as stored: the stored event type name and, when present, the stored payload version (absent means version 1). They never upcast and never rewrite retained payloads; upcasting happens only inside the domain service that deserializes the event. A read that fails because a version has no upcaster path or an upcaster failed surfaces as a typed failure with the event type, version, and sequence, never as current state, a skipped event, or an advanced checkpoint. Tenant input supplies no executable code, assembly path, or CLR type choice.

An ambiguous actor save is reconciled through the typed platform status/readback path backed by a fresh addressed Dapr actor read. Unavailable readback, timeout, or cancellation proves no absence and permits no repeat effect. If an allowed Dapr boundary cannot prove the required safety, keep the operation unavailable/held. Neither UI nor client recovers through direct providers or private actor-state keys, and logical readback never becomes a physical-erasure or provider-receipt claim.

## Component Patterns

Behavioral rules below pair exactly with `DESIGN.md.Components`.

| Component | Behavioral contract |
|---|---|
| Dashboard shell | **Dashboard shell** uses `FrontComposerShell`; exposes shell landmarks, auth/freshness state, and a skip target. Protected state is cleared on identity or scope invalidation. |
| Module navigation | **Module navigation** uses `FrontComposerNavigation`; one `event-store-admin` entry, route-derived selection, accessible name and current state, and no feature-level host entries. |
| Page layout | **Page layout** uses `FcPageLayout`; establishes main/content landmarks and `{spacing.section-gap}` without changing evidence semantics during reflow. |
| Dashboard header | **Dashboard header** uses `FcPageHeader`; exactly one focusable route/selected-tab heading plus authorized environment, tenant, freshness, last-refresh, and bounded utilities. Detail/accordion headings are subordinate. Scope changes announce once and invalidate stale action state. |
| Dashboard tabs | **Dashboard tabs** use `FcPageTabs`; `ActiveTabId` is derived from the route segment and `ActiveTabIdChanged` navigates to the canonical URL. The tablist is named, exposes selected/disabled state, and follows Fluent keyboard behavior. Horizontal tab scrolling is an allowed layout-only CSS exception, never alternate navigation state. |
| Stat summary | **Stat summary** pairs every number with evidence state, source, and observation time. Stale values remain visible only with an explicit stale label. |
| Filter bar | **Filter bar** labels each control, applies only to its associated grid, preserves safe filters in the URL, and never autocompletes denied identities. Invalid input has persistent localized inline text associated with the field; focus reaches the invalid field and no request is sent. Rejected input is not echoed in errors or route state. |
| Evidence grid | **Evidence grid** uses `FluentDataGrid`; exposes accessible row/column context, sort state, busy state, selection, pagination, and one discoverable row-action location. Projection fan-out presents every configured route's safe identity, checkpoint, and `advanced`, `not advanced`, `retry`, or `failure` outcome; partial fan-out never receives aggregate success. Updates preserve focus, scroll, selection, and expanded detail. |
| Status badge | **Status badge** uses `FcStatusBadge`; a localized visible/accessibility label expresses the canonical typed state ID and never depends on color. Contract IDs remain stable across locales. |
| Issue banner | **Issue banner** names affected visible scope, consequence, and a reachable safe action. It is persistent while the condition holds and never exposes raw internals. |
| Operation dialog | **Operation dialog** is modal, labelled, described, cancellable, and focus-contained. It freezes and displays bounded authenticated human subject, service principal/delegation where applicable, reason, credential issuer/expiry, environment, canonical tenant, target, authoritative pre-state, applicable request/correlation/message IDs, effect, blast radius, reversibility, expected evidence, and current `prepare`/`effect`/`commit`/`recovery` phase, then revalidates all of them on submit. Create Tenant uses the same pattern, applies shared tenant canonicalization/reserved-name validation before command construction, and focuses the associated inline tenant-ID error without submission or existence disclosure. Server validation remains authoritative. Audit uncertainty fails closed; protected attribution material remains absent. |
| Detail panel | **Detail panel** is an EventStore-owned labelled non-modal `aside` composed with `FluentCard`; it keeps the source row selected, moves below the grid when space is constrained, and returns focus to that row or a stable grid fallback when closed or removed. It does not trap focus; modal focus rules belong to Operation dialog. |
| Multi-section panel | **Multi-section panel** uses one `FluentAccordion` for two or more titled siblings; headers expose expanded state, primary evidence opens by default, and the only primary grid is never hidden in it. |
| Command lifecycle tracker | **Command lifecycle tracker** exposes an ordered list and current step for `Received`, `Processing`, `EventsStored`, `EventsPublished`, `Completed`, `Rejected`, `PublishFailed`, and `TimedOut`; it names source and observation time. A transport/status-request timeout leaves terminal command evidence unknown; only authoritative evidence may assert the `TimedOut` command state. |
| Projection freshness indicator | **Projection freshness indicator** renders `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, `LocalOnly`, or `Unknown` only from **Evidence and Mutation Contract**. Its localized label, icon, and Fluent V5 color mapping match the shipped Tenants lifecycle contract. |
| Projection connection status | **Projection connection status** uses `FcProjectionConnectionStatus` only for connection and reconciliation notices. A disconnected, discarded, over-limit, or overflow notification triggers bounded refetch; when refetch cannot establish authority, the affected view becomes stale or unavailable. Notification metadata never supplies provenance, lifecycle, route advancement, or completion evidence. |
| Loading skeleton | **Loading skeleton** matches the eventual layout, exposes one busy state on the owning region, and suppresses nonessential shimmer under reduced motion. |
| Empty state | **Empty state** appears only after an authoritative successful query for visible scope and has a safe next action. Loading, denied, unavailable, and stale are not empty. |
| Deferred operation placeholder | **Deferred operation placeholder** is hidden or read-only with tracking context and exact copy “Unavailable in this release.” It exposes no form, submit, accepted, retry, job, or progress behavior. |
| Command palette | **Command palette** uses `FcCommandPalette`; focus enters search, results announce changes without flooding, Escape closes, focus returns to the trigger, and entries obey current route, tenant, role, and deferred policy. |
| Refresh controls | **Refresh controls** separate manual status refresh, automatic-refresh pause/resume, and an approved cadence selector. Refresh never submits or retries a mutation and preserves view context. |
| Live status regions | **Live status regions** consist of one scoped view region and one operation region. The owning route announces view transitions; the accepted operation announces its own result once. Banners, badges, panels, and optional toasts do not independently repeat the same transition. Coalesce repeats and keep terminal outcomes visible outside transient toasts. |
| Protected outcome | **Protected outcome** maps a typed unreadable, expired-idempotency, or unsafe catalog/fence result to bounded localized copy and an authorized safe reason class while protected bytes, raw keys, digests, fences, and catalog internals remain absent from every client channel. It never offers blind retry. |

## State Patterns

### Cross-surface states

| State | Treatment and recovery |
|---|---|
| Cold load | **Loading skeleton** with one regional busy state; no spinner-only page. |
| Refreshing | Keep the last complete view, mark refresh in the view live region, and preserve focus, scroll, filters, selection, expansion, and open dialog. |
| Empty | **Empty state** only after a successful authoritative query for current visible scope. |
| Stale/offline | Keep last complete evidence with scope, observed-at, and last-refresh labels; disable dependent mutation. |
| Admin API unavailable | Global **Issue banner** with safe recovery; stale evidence may remain labelled. |
| SignalR disconnected/reconnected/rejoined | Change connection presentation and trigger bounded typed refetch. Only retrieved evidence changes lifecycle; signal loss or reconnect never announces service failure/recovery or operation completion. |
| SignalR metadata discarded / over limit / overflow | Discard metadata without rendering or logging it, coalesce the signal, and perform a bounded authoritative refetch. If refetch cannot establish state, show stale or unavailable; the signal itself has no authority. |
| Unauthenticated | Clear protected/cache/transient state, cancel polling and background work, retain only a safe route shell, and offer the configured authentication recovery. Interactive OIDC controls remain unavailable until implemented. |
| Session expired | Same clearing/cancellation posture; announce expiry once and return focus to a stable recovery action. |
| Access denied | Fail closed without confirming resource existence; return focus to the initiator or stable route heading. |
| Wrong scope | Clear results and autocomplete, reject the transition, and offer authorized scope selection without echoing the rejected identity. |
| Permission revoked during action | Stop before mutation or treat an already accepted operation as status-only; clear protected input and do not retry. |
| Authentication provider unavailable | Show a bounded unavailable state; do not expose provider endpoints, tokens, or claims and do not offer fake login. |
| Conflict | Non-submitting state that names the changed safe fact and requires refresh/review. |
| Invalid/reserved tenant creation | Persistent localized inline tenant-ID error, associated with the field; focus returns there. No command construction, request, mutation, audit admission, or existence disclosure. |
| Evolution refused / capability lost | Typed bounded outcome in the existing evidence detail; actions follow delivered capability and authority. Retained payload stays immutable; missing mapping/prefix or loader failure never becomes success. |
| Ambiguous save / readback unavailable | Preserve stable operation identity and status-only reconciliation. Readback failure proves no absence and authorizes no second effect or direct-provider fallback. |
| Audit prepare unavailable or ambiguous | Fail closed before effect, show a bounded non-success, and offer only a safe refresh/escalation path. Audit failure never silently permits mutation. |
| Accepted | Neutral persistent state with stable safe operation reference; no success language. |
| Evidence pending | Show expected evidence source and status refresh. No mutation retry. |
| Timeout/cancelled | Preserve accepted identity when available; outcome is unknown until authoritative status resolves. Cancellation never implies server rollback. |
| Terminal failure | Persistent reason class and safe recovery. Retry appears only when authoritative evidence marks it retryable. |
| Idempotency key expired | Show bounded `idempotency_key_expired` guidance without the key, digest, verification tag, fence, or prior intent/result. No downstream call or blind retry occurs. |
| Catalog/fence evidence unknown, corrupt, or ambiguous | Fail closed before action, expose only a bounded reason class and readiness consequence, and never reveal raw catalog bytes, digest, signature, key, or fence value. No blind retry. |
| Projection fan-out partial | Keep per-route results visible and label the aggregate `Partial` or `Not confirmed`; never announce success while any required route is not proven advanced. |
| Erasure facets incomplete | Keep every required facet and its source visible. Pending, unknown, or failed projection, logical, cryptographic, broker, backup, restore-point, cache, export, replica, or legal-hold evidence blocks any full/GDPR erasure completion claim. |
| Unknown | Missing/invalid/expired/mismatched evidence; name consequence and disable dependent mutation. |

### Surface coverage and mutation disposition

| Surface | Empty / stale / unavailable | Auth and scope | Mutation boundary |
|---|---|---|---|
| Overview | No visible activity; last-known values labelled; global API banner | Denied counts omitted | Read-only |
| Commands | No filter matches; status expiry stays distinct from invalid ID | Cross-tenant matches never disclosed | Status refresh distinct from retry/resubmit |
| Streams & Events | No visible evidence; protected/evolution outcomes typed; restore/import remain hidden | Denied streams/types and cross-tenant evolution detail omitted | Read-only unless an approved support action exists; projection removal never claims broader erasure |
| Projections | No visible projections; lag/currentness never inferred; per-route fan-out remains explicit | Denied projection existence omitted | Rebuild/replay requires authoritative `Current`, delivered/environment-ready capability evidence, scope freeze, and explicit availability |
| Tenants & Access | No visible tenants/users; stale grid labelled; undelivered provisioning stays unavailable | Wrong-scope, invalid/reserved tenant, and denial disclose nothing | Gated Create Tenant has zero-request inline validation; creation and role change require canonical tenant, delivered capability, current authority, and fail-closed audit/evidence agreement |
| Topology | No visible resources; unavailable, partial, or catalog mismatch is not healthy/ready | Internal endpoints, claims, raw configuration, catalog/idempotency digests, keys, and fences omitted; approved OCI release identity is separately allow-listed | Read-only safe catalog readiness, topology triage, and supplied release verification; display grants no promotion authority |
| Storage & Snapshots | No evidence; open snapshot work marked unavailable | Storage metadata remains scope-bound | Only explicitly implemented current operations are enabled |
| Recovery | No dead letters/issues after authoritative query; missing delivery/readiness evidence is unavailable, not empty | Denied count, age, and tenant impact omitted | Retry/archive render only when delivered and the active environment passes production-readiness, authorization, catalog, capture, audit, and evidence gates; otherwise hidden or read-only unavailable |
| Deferred & Backlog | No visible items for role | Capability disclosure follows auth first | Never runnable while deferred |
| Settings | No editable settings; stale save disabled | Hidden settings reveal nothing | Implemented preference save only |
| Sample UI | Empty current projection; pending timeout remains stale/unknown | Current consumer auth rules | Submission is accepted-first; later read evidence confirms |
| Tenants UI | Empty visible tenant scope; read model stale/unavailable | Denied tenant/user existence omitted | Projection-confirmed access mutation only |

### Typed protected outcomes

| Outcome | Bounded operator copy | Rule |
|---|---|---|
| `deleted` | “Protected value was deleted.” | No reconstruction or stale cached value. |
| `missing` | “Protected value is not available.” | Do not imply deletion or denial. |
| `denied` | “Protected value cannot be shown for this scope.” | Do not confirm additional identity or content. |
| `unavailable` | “Protected value is temporarily unavailable.” | Offer safe status refresh only. |
| `malformed` | “Protected value could not be read. Reason: malformed.” | No raw bytes or parser detail. |
| `tampered` | “Protected value could not be verified. Reason: tampered.” | Treat as a security-relevant non-success. |
| `opaque` | “Protected value is intentionally opaque.” | Never decode in the client. |

Admission and runtime-safety failures use the same bounded presentation discipline:

| Outcome | Bounded operator copy | Rule |
|---|---|---|
| `idempotency_key_expired` | “This idempotency key has expired. Do not retry with it.” | Reject before downstream work. Do not show the key, digest, verification tag, fence, prior intent, or prior result. |
| Catalog or fence `unknown` / `corrupt` / `ambiguous` | “Runtime routing evidence cannot be verified. No action was taken.” | Fail closed, show only a safe reason class, and offer no blind retry or raw diagnostic material. |

FR37 is committed post-MVP. Its prerequisite security specification is approved-authorized, but that approval does not deliver the engine/package, a production backend, dual-provider parity, rollback proof, or G5. Stories 8.2–8.11 and every successor gate must close before the capability can be presented as available. This vocabulary defines safe presentation where a typed contract exists; it does not claim delivery.

## Interaction Primitives

- Navigation: module entry → route-derived dashboard tab → grid/detail drill-in. The router owns state. Every tenant-bearing route/input uses one explicit AD-27-canonical tenant; no default, duplicate, reserved `system`, or wildcard inference is accepted.
- Keyboard: all tabs, grids, filters, panels, dialogs, accordions, palette results, refresh controls, and actions are fully operable in logical order.
- Refresh: SignalR is a freshness nudge. Polling and manual status refresh fetch authority. Repeated notices are coalesced and bounded. Lost, duplicated, reordered, acknowledged, or absent signals prove no state; reconnect/rejoin and discarded, over-limit, or overflow metadata trigger bounded typed refetch. Failed refetch yields stale/unavailable rather than inferred authority.
- Refresh preferences: pause/resume and approved cadence apply to automatic view refresh, not operation tracking; an accepted operation keeps a visible manual status path.
- Context preservation: background updates do not steal focus, scroll, selection, expansion, filters, or dialog state. If a trigger disappears, focus moves to the owning grid heading or page title.
- Destructive/recovery actions: exact scope, effect, risk, reversibility, human subject or bounded delegation/service principal, reason, issuer/expiry, request/correlation/message identities, audit phase, and evidence are confirmed; no viewport removes those gates. Recovery actions remain absent or read-only until delivery and environment-readiness gates are proven.
- Retry: refresh and recovery are identity-preserving status operations. Expired idempotency or unknown/corrupt/ambiguous catalog/fence evidence never triggers automatic or blind mutation retry.
- Disabled safety: a disabled control has persistent, programmatically associated reason text and a reachable safe next action; a tooltip alone is insufficient.
- Toasts: optional supplement only. They are deduplicated, pauseable, dismissible, focus-safe, and never the sole accepted, pending, failure, or success evidence.

## Accessibility Floor

Behavioral accessibility targets WCAG 2.2 AA; visual contrast is governed by `DESIGN.md`.

- Exactly one focusable route or selected-tab heading; detail and accordion headings are subordinate. The host skip link reaches dashboard main content.
- Tablist/tab, grid/row/column, accordion header/panel, modal dialog, non-modal detail aside, badge/status, filter, and action semantics expose accessible names, roles, values/states, relationships, validation, selection, expansion, busy state, and row context.
- Operation dialog focus enters the heading or first invalid field, stays modal, and returns to the initiating control or a documented stable fallback. Detail panel remains a non-modal aside and never traps focus.
- Validation text is persistent, localized, and programmatically associated with each invalid field; invalid submit sends no request and focuses the first invalid field. Reserved tenant-ID validation gives no existence disclosure.
- One scoped view live region announces route, refresh, and freshness transitions politely. One operation live region announces accepted, pending, and confirmed states politely, and terminal failure, denial, or rejected destructive actions assertively.
- Regions announce transitions only, suppress initial and unchanged refresh chatter, coalesce bursts, and leave terminal outcomes visibly persistent. The route owns view announcements and the operation owns its outcome; banners, badges, panels, and toasts do not repeat an owned transition. Assertive terminal announcements take priority over pending polite chatter.
- Reduced motion disables shimmer, nonessential transitions, auto-scroll, and animated state travel while retaining static progress and state text.
- Reflow succeeds at 320 CSS pixels, 400% browser zoom, and 200% text. Text-spacing overrides preserve content and controls; reading/focus order follows logical order.
- Two-dimensional scrolling is confined to a labelled grid region. Page-level horizontal scrolling, clipped dialogs, off-screen focus, and hover-only information are prohibited.
- Non-text focus, control boundary, selection, and lifecycle indicators remain perceivable in light, dark, system, and forced/high-contrast modes.
- Stable `data-testid` values support tests but are not accessibility evidence; tests also assert role, name, value/state, relationships, focus, and live messages.

## Responsive & Platform

| Width / condition | Required behavior |
|---|---|
| `>= 1280px` | Full host navigation, horizontal tabs, applicable full grid columns, dense filters, and side detail aside where appropriate. |
| `960–1279px` | Compact navigation; keyboard-accessible scrolling tabs; identity, scope, state, and actions retained; secondary metadata moves to detail. |
| `< 960px` | Accessible collapsed navigation; tabs and evidence remain navigable; triage status and simple recovery actions remain visible; dialogs fill the viewport safely. |
| 320 CSS px / 400% zoom / 200% text | Single logical reading flow; no page-level two-dimensional scroll; labelled grid overflow only; critical context and focus remain visible. |

Per surface, keep tenant/environment, primary identity, canonical state, observation time, and safe next action before secondary metadata. Every narrow-screen mutation is either fully usable with all confirmation facts, disabled with an associated reason, or explicitly desktop-required with usable cancel/back. Viewport never changes authorization, evidence state, or feature availability.

The [dashboard mobile render](mockups/dashboard-overview-mobile.png) demonstrates a retained scope summary and grid-contained overflow. The [command mobile render](mockups/command-investigation-mobile.png) demonstrates the evidence panel moving below the grid while the unknown-outcome warning and status-refresh action remain visible.

## Localization and Formatting

- All visible, accessible-name, description, validation, status, dialog, disabled-reason, toast, and live-region copy comes from resource-backed complete strings.
- Format dates, observation times, durations, counts, and plurals with the active locale and an explicit operator-visible time zone where ambiguity matters.
- Preserve raw contractual identifiers while isolating them from surrounding translated grammar and bidirectional text.
- Test every configured locale, fallback locale, diagnostic pseudo-locale, RTL layout, long content, plural/duration forms, and safe truncation.
- Do not assemble translated sentences from fragments or put secret/protected values into format arguments.

## Support-Safe Operations

Sensitive material never enters the DOM, accessibility tree or properties, tooltips, URLs, browser history, clipboard, export, logs, telemetry, client exceptions, or transient caches. This includes bearer tokens, decoded JWTs, raw claims, raw EventStore metadata or payloads, protected bytes, stack traces, cursor and ETag contents, secrets, connection strings, provider endpoints/credentials, raw idempotency keys, idempotency digests, verification tags, canonical-intent descriptors, fence values, retained route-catalog bytes/digests/signatures, and discarded, over-limit, or overflow SignalR metadata. Approved immutable OCI release digests are separately allow-listed identities, described below.

Only allow-listed, bounded identifiers and reason classes required for investigation may render. Tenant authorization and AD-27 canonicalization precede existence disclosure. Invalid or oversized input fails before transport and is not echoed. `/health`, `/alive`, and `/ready` are the anonymously reachable platform health endpoints. PRD NFR1 additionally permits the enumerated, data-free UI-host asset/callback class described in Foundation; both classes require explicit metadata and tests, preserve authenticated fallback, and create no anonymous Admin dashboard.

Topology may show the active safe route/idempotency catalog generation and a bounded readiness state so operators can distinguish ready, partial, mismatched, or unavailable activation. It never renders raw configuration, catalog contents, secrets, keys, catalog/idempotency digests, signatures, fences, internal endpoints, or credential references.

### Release identity and authority

Where an authorized typed contract supplies it, existing Topology detail may show the approved repository, semantic version, source revision, verification state, and shortened/full-copy immutable OCI index digest under Story 7.9. This approved artifact identity is distinct from secret catalog/idempotency material; registry credentials, tokens, raw attestations, and workflow secrets remain absent. A tag never proves what is deployed.

Preserve source publication states exactly: `built` → `evidence-candidate-published` → `evidence-validated` → `release-available` → `production-promoted`. Candidate publication or validated evidence grants no release/promotion authority; missing role-bound records, profile proof, or verification remains unknown/non-authorizing. A supplied authority result retains its required and achieved assurance labels. AD-26's production target remains unratified. This is read-only status within an existing surface, not a release, approval, or restore control.

### Capability and erasure boundaries

Projection removal is reported only as projection read-model/checkpoint removal. A full/GDPR erasure claim remains unavailable while any required logical, projection, cryptographic, broker, backup, restore-point, cache, export, replica, or legal-hold facet is pending, unknown, or failed. Story 7.21 bounds existing MVP crypto-shred wording; it supplies no protected-payload engine, physical-erasure guarantee, or production key-custody proof.

Unavailable capabilities are hidden when no useful read-only context exists. If tracking context is useful, show the **Deferred operation placeholder**. If an authenticated endpoint is retained, it returns the typed `501` outcome after authentication, authorization, and validation; it performs no mutation or audit admission. Recovery is governed by the same rule until its route-specific delivery and environment-readiness gates are proven. Restore/import remain hidden and their legacy `/backups` controls are removal/migration work for Stories 7.4 and 7.14; no file picker, submit, acknowledgment workflow, job, or progress survives that target. Story 7.22's restore posture/drill does not deliver an Admin Restore action or authorize an RTO/RPO claim. Create Tenant follows the existing gated mutation pattern and Story 5.10's zero-request reserved-input branch.

## Inspiration & Anti-patterns

The accepted visual reference is the Microsoft Fluent UI Blazor V5 documentation site's [desktop capture](imports/fluent-ui-v5-home-desktop.png) and [mobile capture](imports/fluent-ui-v5-home-mobile.png): compact navigation, system typography, neutral work canvas, restrained callouts, and collapsed narrow-screen navigation. The captures illustrate composition; FrontComposer and current Fluent roles govern the active theme and component rendering.

Existing decisions reject a custom EventStore palette or type ramp, duplicate shells or feature-level module entries, decorative progress, fake deferred forms, and success inferred from acceptance or notifications. The retained Overview/Commands mocks illustrate those decisions; their fixture values and raw reference markup supply no implementation or conformance evidence.

## Source Traceability

| Requirement / decision | UX contract coverage | Source implementation / gate reference |
|---|---|---|
| FR4 / NFR8 — provenance and projection lifecycle | Evidence fields, freshness indicator, mutation gates | 7.5 typed transport; 7.19 presentation |
| FR34 / NFR15 — admin honesty and delivery semantics | Deferred, conditionally available recovery, accepted/pending/terminal states | 7.1, 7.3–7.5, 7.19; AD-29 and AD-31 gates |
| FR37 / NFR19 / G5 — payload protection | Typed protected outcomes and unavailable boundary | Committed post-MVP; prerequisite spec approval is not engine/package/backend/parity/rollback/G5 delivery; Stories 8.2–8.11 remain gated |
| FR36 — consumer parity closure | Readiness/authority note only; not lifecycle semantics | Consumer parity stories; deployed parity remains open |
| AD-17 / AD-32 — command-status identity and correlation | Contracts-declared v1/v2 MessageId grammar, diagnostic correlation, gateway-authored optional absolute `Location` | 2.15 / G-STATUS-ID; 5.12 declaration codec; 7.5 typed transport and 7.19 presentation |
| AD-15 — projection version | Optional opaque equality-only token within exact lineage; no progress inference | Typed query metadata / 2.11; 7.5 and 7.19 |
| AD-8 / AD-36 — notification failure and binding | Direct production eligibility, loss/reorder/duplicates, metadata ceilings, reconnect/rejoin typed refetch | 2.13 distribution; 2.16 metadata; 5.5 trust contract; source-bound production-profile approval |
| AD-19 — one-to-many projection dispatch | Per-route checkpoint and advancement outcome; no aggregate success for partial fan-out | Projection transport/evidence source plus 7.19 presentation |
| AD-21 / UX-DR1–5, 23 | Host identities, single module, tabs, routes, palette | 7.14 |
| AD-25 / AD-33 — admission and catalog safety | Expired-idempotency and unsafe catalog/fence fail-closed states; safe active generation/readiness | Durable admission gates; 5.12 schema/codec and 5.13 activation; 7.5/7.19 presentation |
| AD-27 / NFR2 — canonical tenant boundary | Explicit lowercase 1–64 tenant grammar, reserved `system` rejection, no wildcard or credential-derived scope | 2.14 / G-TENANT; shared boundary contract and all tenant-bearing adapters |
| Story 5.10 — managed-tenant provisioning guard | Gated Create Tenant within `/tenants`; inline zero-request reserved-input validation | 5.10 with 5.2 prerequisite; 7.5 typed transport and 7.19 presentation |
| AD-29 / AD-31 — audit and recovery readiness | Bounded attribution, phase state, audit fail-closed, recovery action gating | 7.3 and Operations production-wiring evidence before 7.19 actionability |
| AD-10 / AD-16 / AD-36 — human relay and host authentication | Credential-kind separation; explicit NFR1 UI-host exception class; honest login/unavailable boundary | 5.5 / 5.11 JWT and trust closure; 5.14 ingress; 7.16 human login; AD-16 aligned, UI conformance pending |
| AD-13 / AD-34 — evolution and ambiguous saves | Immutable retained payload, typed refusal/capability loss, status-only Dapr reconciliation | 6.6 current amendments; 3.17 infrastructure qualification; 7.5/7.19 presentation |
| AD-11 / AD-26 — release identity and authority | Approved OCI identity; five distinct publication states; assurance-preserving read-only display | 7.9 display; 3.19 authority schema/validator and owner records; production-profile gates remain open |
| AD-35 — McpCli ownership | Sole target CLI/MCP, preserved Admin semantics and UI client boundary | Approved inventory, confidential UI coverage and independent authorization/behavior proof before legacy removal |
| AD-7 / AD-30 — projection removal and full erasure | Separate projection-removal result and per-facet erasure status; no premature completion | 1.14 projection removal; post-MVP legal-policy and erasure workflow gates |
| NFR17-C5 / production restore posture | Bounded crypto-shred wording and deferred Admin restore | 7.21 claim boundary; 7.22 production restore/drill; Operations/data owner supplies numeric targets |
| UX-DR24–30, 38 | Typed Admin outcomes, denial, validation, support safety | 7.5 and 7.19 |
| UX-DR10–21, 24–31, 38–41 | Operational components, evidence, mutations, critical journeys | 7.19 |
| UX-DR6–9, 32–37 | Theme inheritance, accessibility, localization, responsive behavior | 7.20 |
| UX-DR42 | Sample accepted submission and Tenants projection confirmation | Epic 2 consumer stories |
| UJ3 / UJ4 | Exact source journey names, maintainer/operator roles, evidence-based climax and failure | PRD §3.3; **UJ3 - Priya observes projection-confirmed success** and **UJ4 - Nora investigates and recovers a failed operation** in Key Flows |

## Handoff Boundaries

- AD-16 and Story 5.14 now reflect PRD NFR1's enumerated UI-host exception class; this is a planning-contract alignment, not tested UI conformance or production eligibility. Story 7.14's acceptance list includes /types and the existing Type Catalog tab/default policy; the route-manifest implementation and tests remain pending. Document finality confers no readiness or release authority.
- Story 9.3 and custom `G-BASELINE` drift-guard tooling were retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](../sprint-change-proposal-2026-11-29.md)); planning alignment is maintained via standard BMAD planning reviews, GitHub PRs, and maintainer approval, while OR14 retains AD-26 architecture ratification before production promotion. Historical snapshot hashes and epics input digests are retained as archival records.
- The typed freshness horizon, capability availability, and production-profile/issuer qualification remain implementation prerequisites. No local horizon, performance budget, RTO/RPO, provider guarantee, or gate result is invented. Document finality does not satisfy implementation readiness (currently `CONCERNS`, with open technical and architecture prerequisites tracked in PRD §11.4 and [implementation-readiness.md](../implementation-readiness.md)).

## Key Flows

### Flow 1 — UJ4 - Nora investigates and recovers a failed operation (Nora, operator, during a tenant outage)

1. Nora opens **Event Store Admin**; Overview shows stale health with observation and refresh times.
2. She opens Recovery and filters with one explicit AD-27-canonical tenant and her authorized domain scope.
3. A dead-letter row shows safe failure class, age, freshness, and protected outcome.
4. Nora opens the non-modal detail aside; primary evidence is expanded and protected bytes are absent.
5. The UI checks the route-specific delivery, Operations wiring, environment readiness, catalog, capture-before-ack, authorization, and fail-closed audit gates. If any gate is absent or unproven, retry/archive is hidden or read-only with “Unavailable in this release.” and Nora escalates without mutation.
6. Only when every gate is proven does Nora choose retry. The dialog freezes the bounded human subject or delegation/service principal, reason, issuer/expiry, environment, canonical tenant, message, request/correlation identity, risk, reversibility, expected evidence, and `prepare` phase.
7. Audit `prepare` succeeds before the single `effect`; the UI then shows accepted/evidence-pending while `commit` or `recovery` evidence resolves.
8. **Climax:** status refresh shows authoritative dead-letter disposition/count, route outcome, and matching audit evidence; only then is recovery confirmed. If the capability is unavailable, the climax is the equally explicit non-actionable boundary rather than a fabricated recovery.

Failure: audit uncertainty prevents effect. A timeout or ambiguous effect persists “Outcome unknown—do not resubmit”; only status refresh/recovery is available until authoritative retryability resolves. Expired idempotency or unknown/corrupt/ambiguous catalog/fence evidence exposes no raw material and offers no blind retry.

### Flow 2 — Admin tenant provisioning and access review (Marcel, administrator, onboarding support)

1. Marcel opens `/tenants` under Tenants & Access and reviews his authorized environment and current evidence.
2. Create Tenant becomes actionable only when provisioning delivery, environment readiness, current authority, audit, and evidence gates are proven. Otherwise the existing surface gives the explicit unavailable boundary without a runnable form.
3. When actionable, he enters a managed tenant ID. If an input normalizes to reserved `system`, the UI shows a concise localized inline error associated with the tenant-ID field, returns focus to that field, and constructs/submits no command or request; it reveals no tenant/resource existence.
4. A valid canonical ID follows **Mutation progression** through the existing Operation dialog's frozen attribution, target, pre-state, reason, effect, risk, reversibility, identities, audit phase, and expected evidence.
5. Submit revalidates every fact, completes fail-closed audit `prepare`, performs one effect, and shows accepted/evidence-pending. Creation is confirmed only when authoritative tenant projection and audit evidence agree.
6. Marcel selects the now-visible authorized tenant; the grid shows `ProjectionBacked`, `Current`, observation time, and freshness evaluation. A subsequent role change follows the same frozen-context, submit-once path.
7. **Climax:** the authoritative role projection and audit record agree; the row changes and success is announced. If creation was unavailable, the explicit non-actionable boundary in step 2 remains the truthful outcome.

Failure: scope or permission changes before submit produce a non-submitting conflict, clear protected input, and return focus safely. Missing, duplicate, conflicting, invalid, reserved `system`, or inferred-wildcard tenant input performs no lookup or mutation. Reserved creation has zero command/admission, actor, state, status/archive, audit, publication, notification, or downstream effects; server validation remains authoritative.

### Flow 3 — Command investigation (Lea, platform operator, tracing a customer report)

1. Lea opens Commands and searches for a safe message or correlation identifier.
2. The lifecycle distinguishes stored from published events and names source/observation time.
3. She opens the non-modal detail aside and follows the safe stream link.
4. Protected content is represented by a typed outcome; projection evidence is stale.
5. **Climax:** Lea reports that the event was committed but publication evidence is missing and routes it to Recovery without resubmitting.

Failure: malformed or invalid-for-declared-version MessageId and over-limit diagnostic correlation fail inline without calling the API, echoing the input, or describing either as a GUID. Missing gateway `Location` is not repaired or synthesized. A status-request timeout leaves terminal evidence unknown. Expired idempotency and unsafe catalog/fence evidence remain bounded non-retryable states.

### Flow 4 — Deferred operation discovery (Imani, administrator, looking for backup)

1. Imani searches the command palette; no runnable backup command appears.
2. She opens Deferred & Backlog and sees read-only tracking context.
3. `/backups` renders the same canonical unsupported view.
4. Restore/import controls, file pickers, and workflows from legacy `/backups` are hidden/removed under Stories 7.4 and 7.14; no separate route or runnable palette entry remains. A production restore drill does not promote the deferred UI.
5. **Climax:** “Unavailable in this release.” makes the backup boundary explicit without a form, job, or progress state.

Failure: denial is evaluated before capability disclosure. Deferring backup does not automatically change the response to `501`.

### Flow 5 — Sample accepted submission (Alex, developer evaluating the sample)

1. Alex submits an increment through the Sample UI.
2. Validation succeeds and the typed client submits once.
3. The UI shows accepted/evidence-pending, not completion.
4. **Climax:** current projection-backed read evidence reflects the increment before the visible counter changes and success is confirmed. A changed version token alone is not completion evidence.

Failure: timeout remains pending/stale with status refresh and no success or automatic resubmission.

### Flow 6 — UJ3 - Priya observes projection-confirmed success (Priya, Tenants UI maintainer)

1. Priya exercises the Tenants module through its client library within her authorized scope.
2. She confirms exact tenant, user, role, and permission context.
3. Submission shows accepted/evidence-pending.
4. **Climax:** the row changes only when current projection evidence and safe audit attribution agree.

Failure: stale, rebuilding, degraded, unavailable, local-only, handler-computed, unknown-provenance evidence, or denial cannot confirm success; dependent mutation stays disabled without confirming hidden tenants or users.

### Flow 7 — Projection rebuild oversight (Owen, platform operator, repairing lag)

1. Owen opens Projections and sees authoritative operational status separately from consumer lifecycle.
2. He inspects lag, provenance, observation time, last refresh, configured freshness evaluation, and every configured route's checkpoint plus `advanced`, `not advanced`, `retry`, or `failure` outcome.
3. If rebuild is delivered, environment-ready, and authorized, the dialog freezes bounded attribution, reason, issuer/expiry, scope, IDs, pre-state, blast radius, reversibility, expected evidence, and audit phase.
4. The last complete live model remains visible as rebuilding; partial output never becomes live, and partial fan-out is labelled `Partial` or `Not confirmed`, never aggregate success.
5. **Climax:** lifecycle returns to authoritative `Current` with a new observation, every required route's output/checkpoint is proven, and audit commit agrees before dependent mutations re-enable. An optional changed projection-version token is an equality signal within its lineage, never ordered progress proof.

Failure: missing lifecycle transport or any unknown/corrupt/ambiguous catalog/fence state renders `Unknown`; no rebuild action, blind retry, or inferred currentness appears. Projection read-model/checkpoint removal, if separately shown, never claims full/GDPR erasure.

### Flow 8 — Topology diagnosis (Samira, on-call operator, investigating a sidecar issue)

1. Samira opens Topology; service and DAPR evidence is read-only and scope-bound. Safe active catalog generation/readiness and any approved release identity remain distinct from raw catalog/configuration/secrets and from release/promotion authority.
2. A service or catalog activation is unavailable, partial, mismatched, or unverified—not empty, healthy, or ready; the issue banner names consequence and last refresh.
3. She pauses automatic refresh while reading and opens a service detail. If release evidence is supplied, its OCI index identity, verification, publication stage, and assurance remain source-bound; a tag or candidate never becomes deployed/production-promoted.
4. **Climax:** manual refresh returns safe current evidence while her focus, expansion, and scroll remain stable.

Failure: authentication-provider, Admin API, or catalog-validation failure reveals no endpoints, claims, tokens, raw configuration, retained catalog bytes, digests, keys, signatures, or fences.

### Flow 9 — Snapshot evidence review (Gabriel, capacity operator, checking a hot stream)

1. Gabriel opens Storage & Snapshots and filters to authorized storage evidence.
2. The grid retains primary identity, state, and observation time; secondary metadata moves to detail on narrow width.
3. Open snapshot-runtime work appears unavailable rather than runnable.
4. **Climax:** Gabriel identifies the latest implemented snapshot evidence without mistaking open projection-cost work for delivered capability.

Failure: missing evidence is `Unknown`; no local age or ETag calculation fabricates freshness.

### Flow 10 — Safe preference change (Asha, administrator, reducing refresh frequency)

1. Asha opens Settings and chooses an approved automatic-refresh cadence.
2. The setting explains that operation status remains manually refreshable and mutations are never retried.
3. Scope is revalidated on save.
4. **Climax:** the preference persists, the page announces it once, and the current evidence view remains unchanged.

Failure: stale or revoked scope disables save with an associated reason and safe route recovery.

### Flow 11 — Bookmarked deep-link arrival (Mateo, support engineer, opening a shared command link)

1. Mateo opens an authorized `/commands` bookmark.
2. The router selects `event-store-admin`, activates Commands, restores safe filters, and focuses the page title.
3. He opens the referenced row without a legacy duplicate page.
4. **Climax:** browser Back returns to the same Commands filters, selection context, and module state.

Failure: malformed, over-limit, denied, reserved `system`, wildcard-inferred, or cross-tenant route state fails closed and does not disclose whether the command exists or echo rejected route input.
