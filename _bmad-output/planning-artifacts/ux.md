# UX Handoff — Hexalith.EventStore Phase 4

Status: final
Updated: 2026-11-29

This is the canonical top-level UX handoff expected by `prd.md`,
`architecture.md`, and `epics.md`. The detailed source is the sharded artifact
rooted at:

- `_bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/index.md`

Canonical UX documents:

- `_bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/DESIGN.md`
- `_bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/EXPERIENCE.md`

`DESIGN.md` and `EXPERIENCE.md` win on conflict with mockups, screenshots,
validation artifacts, older review findings, archived UX exports, or legacy
`Admin.UI` behavior. The current update reconciles repository revision
`c60503c13069fde13f329f2166ff39c90c3661c4` plus the input-snapshot digests recorded in
`EXPERIENCE.md`.

UX document finality is not implementation readiness. The current PRD
readiness verdict is `CONCERNS` (superseding the historical 2026-10-06
`blocked` / `reject` assessment per [implementation-readiness.md](implementation-readiness.md));
this handoff authorizes no release, deployment, migration, or `READY` claim.

FR4/NFR8 govern projection provenance and lifecycle: `Current`, `Stale`,
`Rebuilding`, `Degraded`, `Unavailable`, `LocalOnly`, and fail-safe `Unknown`.
FR36 governs consumer parity closure and does not define lifecycle semantics.

The [2026-10-07 reconciliation](ux-designs/ux-eventstore-2026-07-05/reconcile-current-sources-2026-10-07.md) updates the detailed pair against current product and architecture authority. It retains the ten-tab information architecture and Overview/Commands visual references; adds the gated Create Tenant flow required by Story 5.10; and assigns legacy restore/import control removal to Stories 7.4/7.14 under the existing deferred-operation policy. It also aligns command identifiers, projection-version equality, human authorization relay, notification failures, evolution outcomes, and safe release identity.

`/projections`, `/dapr`, `/services`, and `/health` retain their evidence-based behavior, including `Unknown` fail-safe handling. Reconnect/rejoin fetches authoritative typed evidence; notification delivery, absence, loss, duplicates, or ordering never establishes freshness or completion. Story 2.13 retains cross-replica authorization and group-isolation evidence. See [PRD §8.4](prd.md#84-dapr-infrastructure-boundary) and the [boundary guide](../../docs/concepts/dapr-infrastructure-boundary.md).

AD-16 and Story 5.14 now reflect PRD NFR1's enumerated UI-host exception class; this is a planning-contract alignment, not tested UI conformance or production eligibility. Story 7.14's acceptance list includes /types and the existing Type Catalog tab/default policy; the route-manifest implementation and tests remain pending. Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), Story 9.3 and custom G-BASELINE manifest tooling are retired; planning alignment is maintained via normal BMAD planning reviews, GitHub PRs, and maintainer approval, while OR14 retains AD-26 architecture ratification before production promotion. Document finality confers no readiness or release authority. The [approved 2026-11-09 correction](sprint-change-proposal-2026-11-09-readiness-recovery.md) records the prior planning alignment, and the October 7 source snapshot and existing epics UX digests remain historical records.

The brownfield target is `src/Hexalith.EventStore.Admin.UI`, evolved in place
under service/resource/DAPR/container identity `eventstore-admin-ui` and
FrontComposer module `event-store-admin`. No second UI host or duplicate page
implementation is created.

Quantitative UI performance budgets remain a documented non-blocking follow-up
until measured production baselines exist. The live `/types` route and its
events, commands, and aggregates views are canonical under Streams & Events.
