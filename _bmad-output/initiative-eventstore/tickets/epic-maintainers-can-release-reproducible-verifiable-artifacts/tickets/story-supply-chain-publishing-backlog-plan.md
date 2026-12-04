---
created: 2026-07-15
story_id: '3.9'
story_key: 3-9-supply-chain-publishing-backlog
status: done
split_from: 3-7-shared-ci-cd-security-gates-and-supply-chain-backlog
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 9
type: feature
v6_key: 3-9-supply-chain-publishing-backlog
---

# Story 3.9: Supply-Chain Publishing Backlog

Status: done

## Review Product

Create and review `_bmad-output/initiative-eventstore/backlog/supply-chain-publishing.md`
covering unresolved trusted publishing, attestations, SBOM, provenance, and credential
modernization. Every item must state scope, owner, dependencies, risks, validation
expectations, and current evidence paths. Completed manifest/package safeguards remain
closed, and this planning story authorizes no publishing or runtime change.

The parent Story 3.7 spec/doc identifies the themes. On 2026-08-01, Administrator was
explicitly authorized during code-review triage to act as the delegate for both Paige's
artifact ownership and Amelia's feasibility/current-workflow review. The resulting product
records seven open items, a five-theme coverage crosswalk, current evidence paths, validation
results, and the closed safeguard baseline. Its accepted disposition authorizes no publishing
or runtime change.

### Review Findings

- [x] [Review][Patch] Record Administrator as the authorized Paige/Amelia delegate and capture final acceptance after review [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:23] — resolved decision: Administrator authorized delegation for both roles.
- [x] [Review][Patch] Create the required standalone supply-chain publishing backlog product [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:16]
- [x] [Review][Patch] Require an item or explicit evidence-backed no-gap disposition for every named supply-chain theme [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:17]
- [x] [Review][Patch] Define backlog item schema, lifecycle classification, and accountable-owner semantics [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:18]
- [x] [Review][Patch] Require evidence paths to resolve and record freshness verification [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:19]
- [x] [Review][Patch] Record current workflow/document inspection and focused validation evidence [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:22]
- [x] [Review][Patch] Inventory completed manifest/package safeguards and their closure evidence [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:19]
- [x] [Review][Patch] Add a review checklist and traceability from each backlog entry to source evidence and validation [_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md:24]


## Migrated epic acceptance criteria

**Given** current release callers, semantic-release commands, credential guidance, package validators, security callers, and release evidence are inspected
**When** unresolved supply-chain work is cataloged
**Then** the standalone backlog contains exactly the evidenced open inventory rather than hiding items in a completed implementation story
**And** every cited repository-relative evidence path exists and records its verification date.

**Given** trusted publishing, attestations, SBOMs, provenance, and credential modernization are required themes
**When** theme completeness is reviewed
**Then** each theme maps to at least one open item or an explicit evidence-backed no-gap disposition
**And** the accepted crosswalk maps trusted publishing to SCP-1, attestations to SCP-4/SCP-5, SBOM to SCP-3, provenance to SCP-3–SCP-7, and credential modernization to SCP-1/SCP-2.

**Given** a backlog item is recorded
**When** its schema is validated
**Then** it states lifecycle, scope, accountable owner roles, dependencies, risks, minimum validation expectations, and current evidence paths
**And** naming an external owner records coordination need without claiming that owner has accepted delivery.

**Given** lifecycle classifications are used
**When** an item's status is reviewed
**Then** `open`, `blocked`, `accepted-risk`, and `closed` retain their documented distinct meanings and review requirements
**And** no open gap is represented as implemented merely because its feasibility was reviewed.

**Given** manifest, archive/consumer, exact-source/publisher, credential/destination, and OCI mapping controls are already complete
**When** the backlog baseline is assembled
**Then** each closed safeguard is listed with its current evidence paths and remains closed
**And** changing or reopening one requires a new approved implementation story.

**Given** focused read-only validation runs
**When** credential/theme, shared-reference, publication-capability, and evidence-path scans execute
**Then** current API-key/Zot use and all seven unresolved items are evidenced, the release caller's immutable pin and other callers' current policy are classified, and no hidden trusted publishing, SBOM, attestation, or signing capability is found
**And** validation performs no external publication or settings mutation.

**Given** Paige and Amelia review is required
**When** Administrator acts under the recorded explicit delegation
**Then** the seven-item inventory, feasibility boundary, evidence paths, and closed-control baseline receive a dated accepted disposition
**And** delegation does not accept implementation ownership for external maintainers.

**Given** Story 3.9 is complete
**When** any future team reads the artifact
**Then** it can select a separately approved, owner-coordinated implementation story with defined risks and validation expectations
**And** this planning story itself authorizes no publishing, workflow, credential, registry, package, container, repository, or runtime change.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R9 — FR25 in the approved v6 planning sources.
- R18 — NFR11 in the approved v6 planning sources.
