# Readiness Gates

## Current Verdict

**Planning ready. Runtime qualification and production promotion remain blocked.** The
complete canonical production profile and applicable qualification evidence are outstanding.
Use the Path C1 story for execution where earlier epic wording diverges.
[Current reconciliation](architecture-reconciliation.md)

| Gate | Required evidence |
| --- | --- |
| Architecture and handoff | Trace the final AD-1 through AD-36 to accountable stories and applicable evidence. Use the finalized spine and Story 4.16 when earlier epic text conflicts. |
| G-APPEND | Story 4.16 AC1–AC11 prove the PostgreSQL write-once trigger, revision CAS, atomic rollback, failover, authorized erasure, role isolation and removal of each tested barrier. Use fresh owning-actor Dapr readback on the bound profile. Story 4.5's race observation supplies historical evidence only. |
| AD-26 and G-PUBLICATION-AUTH | Bind the canonical Platform profile, exact runtime, PostgreSQL/Kafka components, Path C1 trigger, roles, `StateRevision`, erasure and writer inventory, deployed topology, OpenBao, workload issuer, active catalog and restore posture. Qualify on the production path and obtain maintainer PR/release approval with green CI. |
| Applicable PRD gates | Use the active technical gates in PRD §11.4 and the finalized spine's verification rules. |

The remaining sections retain the September 2026 evidence and planning baseline as historical
traceability. Dated authority workflows and gate dispositions belong to that baseline.

## Deployed-Parity Authority

| Slice | Owns | Prerequisite | Does not authorize |
| --- | --- | --- | --- |
| Story 1.20 | Completed source/package parity | None from Epic 3 | Deployed parity, release, deployment, or consumer removal |
| Story 3.12 | Completed historical multi-platform correction | Existing predecessors | Reopening Story 1.20 or supplying current positive parity |
| Story 3.13 | Content-bound rejected `v3.94.1` disposition | Retained immutable evidence and exact rejection receipts | Positive FR36 parity, release, deployment, or consumer removal |
| Story 3.14 | Provenance correction and a separately authorized later release | Authenticated, durable, unexpired, one-use release authority | Story 3.15 acceptance, deployment, or consumer removal |
| Story 3.15 | Independent positive deployed-runtime parity | Completed Stories 1.20 and 3.14 | Deployment or consumer removal |

## September Blocking Gates

| Gate | Required evidence |
| --- | --- |
| Planning baseline | `prd.md`, governing draft `architecture.md`, canonical `ux.md`, `epics.md`, this SPEC package, and both adopted story-migration crosswalks exist. The PRD owns FR/NFR wording and remains `blocked`/`reject`; architecture governs implementation decisions; AD-26 still requires owner disposition; `epics.md` must substantively reconcile the current inputs and assign every AD-26 through AD-33 consequence before handoff. |
| Architecture preservation | The governing draft `architecture.md` SHA-256 is `7e3dbc7bd335034bd9b98cadfed8b14650b7d811321b326b8f32e1b280960d51` and its memlog SHA-256 is `7fc7acfbc3f5ae838a9922eab9553f15a95a4f3b788ef044f82c1e09119a98df`. A reviewer parses exactly AD-1 through AD-33 with no gaps, duplicates, or renumbering and confirms AD-26 remains an assumption until separately accepted. |
| Architecture-to-epic handoff | `epics.md` preserves all existing story identities, resolves the conflicts in `architecture-reconciliation.md`, assigns focused ownership and evidence for AD-26 through AD-33, and records current PRD and architecture digests only after substantive reconciliation and renewed approval. Completed evidence is narrowed rather than rewritten; new obligations receive successor stories where necessary. |
| Production profile | Owners first ratify or replace the AD-26 assumption. The resulting versioned `deploy/dapr/production-profile.yaml` binds exact DAPR image/CLI compatibility, sidecars, actor state store, an approved durable broker, resiliency, OpenBao, app IDs, scopes/ACLs, route/idempotency catalog digests, restore posture, and production-path evidence. Redis and Cosmos evidence cannot pass the current proposed profile. |
| Tenant canonicalization | One Contracts-owned canonicalizer enforces exactly one explicit lowercase 1-64-character tenant across request and `eventstore:tenant` grants, rejects missing/duplicate/conflicting/invalid/public-`system` scope before routing or state, and proves unchanged canonical propagation through every boundary. |
| DAPR app channel | Every non-Development DAPR app endpoint validates one `dapr-api-token` against startup `APP_API_TOKEN` using shared constant-time middleware. Missing configuration, alternate credential substitution, claimed caller app ID, mTLS, or ACL success cannot pass this gate. |
| Admin attribution | Every Admin mutation proves authenticated operator pass-through or bounded issuer-validated delegation and one resumable prepare/effect/commit/recovery mutation-audit unit; audit failure, manufactured human identity, or best-effort post-effect logging fails. |
| Erasure phases | Story 1.14 evidence is accepted only for AD-7 projection removal. Any AD-30 claim requires a domain-policy-owned workflow ID, fenced phases, and separate logical, projection, cryptographic, broker, backup, restore-point, cache, export, replica, and legal-hold results with no inferred overall completion. |
| Dead-letter capture | Every production subscriber acknowledges poison/terminal rejection only after the AD-31 sink durably accepts the tenant/domain `MessageId` record. `eventstore-operations` remains non-production until topology, release, AD-28, AD-29, tenant/target, common-catalog, quarantine, and replay evidence pass. |
| Correlation identity | `Contracts` enforces `X-Correlation-ID` as 1-128 ASCII alphanumeric/hyphen characters; only the first public boundary accepts or mints, downstream replacements are rejected, and correlation never selects command status or substitutes for `traceparent`. |
| Unified catalog | One retained-byte `deploy/dapr/eventstore-routing-catalog.json` joins route and idempotency facets with stable route-entry IDs and one root generation. Every required host validates identical root/facet digests through prepare/ready/commit or rolls back; non-Development overrides, partial generations, and mismatches fail readiness. |
| Deployed-parity handoff | Story 3.13 remains the negative `v3.94.1` disposition, Story 3.14 remains separately authorized corrective release evidence, and Story 3.15 alone may establish positive exact-lineage parity. Current Story 3.15 `in-progress` status grants no parity, deployment, or migration authority. |
| Story 3.13 identity | The disposition binds source `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`, review subject `6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`, literal `https` in `source`/`url`/`documentation`, absent `revision`, null deployed identity, false deployment authorization, and matching authenticated rejection receipts from the EventStore owner, Release owner, and Test Architect. |
| Story 3.13 key | Rename the 3.13 file, key, and every reference only within the complete validated planning set. If the tracker treats keys as immutable, retain `3-13-deployed-runtime-parity-closure`, update display semantics everywhere, and reject duplicate 3.13 rows. |
| Dependency direction | Stories 3.13-3.15 do not gate or reopen completed Stories 1.20 or 3.12. Story 3.14 precedes Story 3.15. Story 2.6 uses deterministic presentation fixtures; Story 2.11 alone owns generated REST/Tenants production provenance proof. |
| Focused story slicing | Story 4.8 is an evidence ledger whose implementation is owned by Stories 4.9-4.15. Former umbrella Story 8.2 is replaced by Stories 8.2-8.11. Story 7.14 is limited to shell/routes while Stories 7.19 and 7.20 own client/evidence integration and conformance. No ledger or umbrella is treated as an executable story. |
| Migration audit | The 2026-07-15 and 2026-08-01 story-ID crosswalks preserve old-to-new identities, statuses, active-file supersession, implementation evidence, focused tests, review results, and external approval/SHA evidence. A child inherits `done` only where the crosswalk proves it; otherwise it is `review`, `ready-for-dev`, or `backlog` as recorded. |
| Tenants authority | Stories 1.9-1.10, 2.4-2.7, and 4.7 cannot become `done` without maintainer-approved PR/commit evidence, exact Tenants SHA, accepted scope, source/package-mode validation, and an explicit no-approval disposition. |
| Reserved tenant | Story 5.10 rejects the reserved `system` tenant name before state access or side effects and proves case/normalization behavior through the production provisioning boundary. |
| Release and parity authority | Story 3.14 authenticates the Release owner, reserves one authority to one run/attempt, binds every external write, and proves complete AD-11 packages/raw bytes/lengths/media types/OCI graph/provenance/two-platform smokes. Partial publication remains immutable non-authorizing evidence; retry requires a new version and authority. Story 3.15 requires explicit `deployed_runtime_parity: available` and independently derives every lineage edge from trusted facts and retained canonical bytes. |
| Parity receipts | Each Story 3.15 receipt records authenticated identity, exact EventStore-owner, Release-owner, or Test-Architect role, recomputed subject digest, explicit outcome, timestamp, and validity. The verifier validates its signature or immutable approval identity against the exact packet-bound owner-role registry; any subject, evidence, registry, receipt, or validity change fails closed. |
| Consumer parity | Consumer removal binds each capability catalog and owner-role registry by canonical owner/path/schema/version/content digest, the consumer repository/commit, trusted nonempty applicable-mode matrix, and exact removal subject. Empty, unknown, omitted, or failing active modes block. Only a valid authenticated Consumer-owner `consumer-removal-authorized` receipt binding every required digest, timestamp, and validity permits deletion. A consumer repository SHA is never compared with the EventStore SHA. |
| OQ8 platform | Stories 4.9-4.13 implement trusted admission, digest-directory rotation, state/fence behavior, expiry/tombstones, and legacy reconciliation. Stories 4.14-4.15 own only the EventStore source-side platform packet; Folders owns canonical `oq8-idempotency-evidence.yaml` and OQ8 closure. Story 4.14 evidence against `oq8-postgresql-v1` remains correctness evidence, not complete AD-26 production-profile authority; the Story 4.8 ledger carries no executable status. |
| Admin UI ownership | Stories 7.14, 7.19, and 7.20 evolve `src/Hexalith.EventStore.Admin.UI` in place under `eventstore-admin-ui`, using matching FrontComposer and Fluent UI V5 packages from the live Builds catalog. No dated literal becomes package authority, and no second UI host, duplicate legacy page implementation, or unapproved performance budget is created. |
| Backlog story shape | Stories 7.15-7.18 independently govern GDPR-1, IAM-1, KIT-1, and REST generator hardening artifacts. |
| Typed gateway composition | `AddEventStoreGatewayClient(...)` registers the typed client only. Callers opting into DAPR explicitly chain `.AddEventStoreDaprServiceInvocation(appId, apiToken)` last so it is the innermost transport decorator and replaces control-plane headers. Current fail-open omission or per-host handler reimplementation fails structural readiness. |
| Admin request-size safety | Story 5.2 acceptance uses concrete limits: `1_048_576` bytes for representative admin JSON write/sandbox bodies and `10 * 1024 * 1024` bytes for `AdminBackupsController.ImportStream`; "tested or documented" is insufficient. |
| Epic 6 accounting | Spec stories are architecture/readiness enablers, not runtime implementation progress. Stories 6.1, 6.3, and 6.5 authorize Stories 6.2, 6.4, and 6.6 only after approval. Story 6.2 proves `snapshot size <= folded-state payload size + MaxSnapshotEnvelopeOverheadBytes` using Story 6.1's numeric bound. |
| Story 7.6 AD-24 contract | Four BDD scenarios prove startup failure, runtime loss/recovery, acknowledged rotation, and real-OpenBao least privilege. The singleton DAPR `openbao` component uses `secretstores.hashicorp.vault` v1 and the value-free `deploy/dapr/openbao-secret-contract.yaml` drives shapes, consumers, lifecycle, component scopes, DAPR default-deny `allowedSecrets`, and matching OpenBao ACLs. Digest-key retirement additionally requires the activated AD-25/AD-33 catalog to prove zero live references. |
| Secret profile conformance | Bootstrap inputs are acyclic; required-secret failures gate readiness; rotation is generation-aware publish-overlap-acknowledge-revoke; and release evidence uses real OpenBao. Local substitutes are not production proof, and Azure Container Apps managed DAPR cannot claim AD-24 compliance without a separately approved compatible profile. |
| Payload authorization | Story 8.1 approval authorizes Story 8.2 only. The sequence is `8.2 -> 8.3 -> (8.4 and 8.5) -> 8.6 -> 8.7 -> 8.8 -> 8.9 -> 8.10 -> 8.11`; every story remains blocked until its predecessor and evidence gates pass. |
| Payload packages and closure | Story 8.8 alone creates the two payload-protection packages and atomically changes `tools/release-packages.json` from 14 to 16 entries; it does not modify `AGENTS.md`, `CLAUDE.md`, or `.github/copilot-instructions.md`. Story 8.11 alone records G5 `available` after exact source/package/backend identities, EventStore goldens, Parties dual-provider parity, rollback after `pdenc-v2` writes, and owner/security approval. |
| High-risk NFR traceability | NFR1-NFR4, NFR7-NFR11, NFR14-NFR17, and NFR19 map to concrete story coverage and persisted-evidence validation. |
| UX readiness | `ux.md` and the August UX handoff cover Sample accepted-submission behavior, Tenants projection-confirmed states, Admin unavailable-operation behavior, support-safe states, accessibility/localization evidence, dates/source traceability, and in-place FrontComposer/Fluent UI V5 governance. |
| Readiness rerun | Only after the PRD maintenance, architecture-to-epic handoff, lifecycle reconciliation, and every other PRD blocker close can a fresh assessment validate FR1-FR37, NFR1-NFR19, and AD-1 through AD-33. The assessment must report no stale production claim, ungoverned dependency, contradictory story rule, missing owner, or Development-only evidence used for production. Epic 8 remains separately gated post-MVP work. |

## Approved Story Migration

| Prior identity | Current identity or disposition |
| --- | --- |
| 1.3 | 1.3 persisted store/policy; 1.4 deterministic fake; 1.5 protected cursor codec |
| 1.6 | 1.8 Sample adoption; 1.9 Tenants query/read-model; 1.10 Tenants projection/consumer; 1.11 guardrails |
| 1.4-1.15 | 1.6-1.7 and 1.12-1.20 per the 2026-07-15 crosswalk |
| 1.20 deployed path | 1.20 remains completed source/package closure; 3.13 owns rejected `v3.94.1` disposition; 3.14 owns a separately authorized corrective release; 3.15 owns independent positive deployed-runtime closure |
| 2.4 | 2.4 contracts/routes; 2.5 external host; 2.6 deterministic UI/UX presentation; 2.7 compatibility/package mode |
| 2.5-2.8 | 2.8-2.11, with 2.11 exclusively owning production provenance |
| 3.7 | 3.7 caller migration; 3.8 reference/validation safety; 3.9 supply-chain backlog |
| 3.8 | 3.10 generated API smoke preflight |
| 4.8 executable story | 4.8 evidence ledger; 4.9 trusted admission; 4.10 digest directory; 4.11 state/fence; 4.12 expiry/tombstone; 4.13 legacy migration; 4.14 multi-host evidence; 4.15 closure/handoff |
| 5.6 | 5.6 AppHost loading; 5.7 production DAPR parity; 5.8 drift tests; 5.9 operator docs |
| New | 5.10 reserved-system-tenant provisioning guard |
| 7.2 | 7.2 claims; 7.3 audit; 7.4 deferred operations; 7.5 typed client |
| 7.3 | 7.6 secret store; 7.7 readiness/app health; 7.8 resiliency; 7.9 immutable images |
| 7.4 | 7.10 integration CI; 7.11 persisted evidence; 7.12 test reclassification; 7.13 advisory/performance workflow |
| 7.5 | 7.15 GDPR; 7.16 Admin OIDC; 7.17 aggregate test kit; 7.18 REST generator hardening |
| 7.14 umbrella | 7.14 shell/routes; 7.19 typed-client/evidence states; 7.20 accessibility/localization/responsive conformance |
| 8.2 umbrella | 8.2 contracts/goldens; 8.3 core crypto; 8.4 compatibility readers; 8.5 policy/key lifecycle; 8.6 Azure adapter; 8.7 server integration; 8.8 packages/release; 8.9 Parties parity; 8.10 rollback; 8.11 G5 closure |

## Minimum Readiness-Gate NFR Coverage

This table mirrors the PRD section 11.2 minimum gate set. The comprehensive registry in
`requirements-traceability.md` may name additional supporting stories. It reflects the current
epic plan and is not completion authority for AD-26 through AD-33 until the required epic update
assigns those decisions to focused stories.

| NFR | Primary story coverage |
| --- | --- |
| NFR1 | 5.2, 5.3, 5.5, 7.2, 7.3 |
| NFR2 | 2.5, 5.2, 5.5, 5.6, 5.10 |
| NFR3 | 5.3 |
| NFR4 | 5.3, 7.6 |
| NFR6 | 1.13, 7.1 |
| NFR7 | 4.1, 4.2, 4.4, 4.5, 4.9-4.15, 5.1 (September baseline). Story 4.16 owns current class (c) prevention. |
| NFR8 | 1.16, 1.19, 6.2-6.4 |
| NFR9 | 3.5, 3.8, 3.11-3.14 |
| NFR10 | 3.1, 3.11, 7.10 |
| NFR11 | 3.6, 3.12, 3.14, 8.8 |
| NFR14 | 2.3, 2.5, 2.6, 7.14, 7.19 |
| NFR15 | 7.3, 7.4, 7.19 |
| NFR16 | 1.9-1.15, 3.11-3.15, 4.9-4.15, 7.10, 8.2-8.11 |
| NFR17 | 3.12, 3.14, 5.6, 7.6-7.9 |
| NFR19 | 8.1-8.11 |

## Invalid Evidence

- Do not optimize for fewer stories if that preserves unreviewable multi-concern stories.
- Do not count API smoke responses as integration evidence where persisted state-store, read-model, or CloudEvent evidence is required.
- Do not satisfy UI readiness by documenting intent only; UI stories still need component/governance evidence in `ux.md` and tests.
- Do not grant `done` to a split child from parent status alone; require the dated evidence crosswalk.
- Do not compare the consuming repository commit to the approved EventStore runtime SHA.
- Do not treat Story 3.13 completion, a Story 3.14 release authority, a mutable tag, workflow success, smoke success, or free-form approval as positive parity, deployment, or consumer-removal authority.
- Do not accept a parity or removal receipt after any bound release, evidence, catalog, role-registry, consumer, mode-matrix, or removal-subject digest changes.
- Do not count a manifest scan, local substitute, or mocked secret store as real-OpenBao production evidence.
- Do not conflate AD-24 operational secrets with AD-23 or the payload-protection KEK backend.
- Do not count Epic 6 specification enablers as runtime implementation progress.
- Do not treat a matching input digest as substantive PRD/architecture/epic reconciliation or as acceptance of AD-26.
