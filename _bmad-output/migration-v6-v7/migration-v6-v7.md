---
type: migration
title: "EventStore BMAD v6 to v7 migration"
status: done
created: 2026-12-04
---

# EventStore BMAD v6 to v7 migration

Approved with local checkpoints. The work is complete and no commits were pushed.

## Scope and decisions

- Verified full pre-migration backup: `.v6-v7-migration-backup-20261204-1924/`. The output is about 2.5 GiB and includes ignored operational evidence. The backup is ignored by Git and is not a deliverable.
- Source: `_bmad-output/planning-artifacts/` (338 files) and `_bmad-output/implementation-artifacts/` (20,134 files). Keep the store in this repository, with no sibling-repository, remote, or CI change.
- Create `_bmad-output/initiative-eventstore/`, its tickets folder, and the v7 backlog and archive. Set the active initiative and update the approved design-system path. Preserve the governance customization.
- Preserve all 147 tracked stories and their IDs via `v6_key`. Sprint authority is 101 done, 33 backlog, 11 in progress and 2 in review. The 13 active stories were cut over with their statuses unchanged.
- Fold unstarted story records into their entries and archive their source files unchanged. Keep one joined plan per started story, preserving original criteria and reviewed history. Where a done story has no build record, create a labeled historical stub and do not infer a baseline.
- Keep 4.8 as non-executable archived evidence, not a queued ticket. Its source explicitly delegates implementation to 4.9–4.15. Keep the superseded Epic 9 closed.
- Preserve the byte-pinned PRD, architecture, epics, Story 4.17 spec and other files that existing scripts, tests and published links expect at v6 paths. Those paths survive as compatibility copies or untouched originals, not as the new board. Keep the phase-4 workflow unchanged. Use one canonical deferred-work ledger and test both entry points before switching Loop to ticket mode.
- Preserve dated versions and the existing archive. Move project UX and other live planning documents by folder. Keep standalone specs with no stories as related documents rather than inventing duplicate tickets. Keep project context, party-mode memory, TEA outputs and unclassified implementation evidence where they are. Never stage ignored evidence or run output.
- Remove only the 34 project-local skill IDs the v7 setup tool reports as retired, and their obsolete command wrappers where those wrappers point at retired IDs. Preserve the v7 replacements and unrelated skills. Remove obsolete v6 runtime/config only after the new board works and any still-consumed compatibility inputs are identified.
- Git scope: the user approved local checkpoint commits on this branch. No remote or submodule changes.

## Story mapping

The target ticket id is the existing epic and story ID. Migrated plan names follow the stable sprint slugs, and the source paths are recovered from the backup. Each mapped status is carried forward, never inferred from implementation activity.

| v6 key | v7 ticket | v7 status | v7 plan |
| --- | --- | --- | --- |
| `1-1-canonical-domain-service-sdk-host` | 1.1 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-canonical-domain-service-sdk-host-plan.md` |
| `1-2-domain-query-routing-and-response-provenance` | 1.2 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-domain-query-routing-and-response-provenance-plan.md` |
| `1-3-persisted-read-model-store-and-write-policy` | 1.3 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-persisted-read-model-store-and-write-policy-plan.md` |
| `1-4-deterministic-read-model-testing-fake` | 1.4 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-deterministic-read-model-testing-fake-plan.md` |
| `1-5-protected-query-cursor-codec` | 1.5 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-protected-query-cursor-codec-plan.md` |
| `1-6-projection-and-domain-event-consumer-seams` | 1.6 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-projection-and-domain-event-consumer-seams-plan.md` |
| `1-7-domain-module-hosting-observability` | 1.7 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-domain-module-hosting-observability-plan.md` |
| `1-8-sample-domain-centric-adoption` | 1.8 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md` |
| `1-9-tenants-query-and-read-model-adoption` | 1.9 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-tenants-query-and-read-model-adoption-plan.md` |
| `1-10-tenants-projection-and-event-consumer-adoption` | 1.10 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-tenants-projection-and-event-consumer-adoption-plan.md` |
| `1-11-domain-module-adoption-guardrails` | 1.11 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-domain-module-adoption-guardrails-plan.md` |
| `1-12-domainservice-packaging-and-governance` | 1.12 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-domainservice-packaging-and-governance-plan.md` |
| `1-13-projection-and-query-sdk-owner-parity-proof` | 1.13 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-projection-and-query-sdk-owner-parity-proof-plan.md` |
| `1-14-read-model-and-projection-checkpoint-erasure` | 1.14 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-read-model-and-projection-checkpoint-erasure-plan.md` |
| `1-15-coordinated-read-model-batch-writes` | 1.15 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-coordinated-read-model-batch-writes-plan.md` |
| `1-16-complete-projection-freshness-lifecycle` | 1.16 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-complete-projection-freshness-lifecycle-plan.md` |
| `1-17-asynchronous-multi-projection-dispatch` | 1.17 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-asynchronous-multi-projection-dispatch-plan.md` |
| `1-18-projection-handler-delivery-idempotency` | 1.18 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-projection-handler-delivery-idempotency-plan.md` |
| `1-19-correct-paged-rebuild-and-replay-equivalence` | 1.19 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-correct-paged-rebuild-and-replay-equivalence-plan.md` |
| `1-20-owner-approved-parity-closure-and-runtime-pin` | 1.20 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-owner-approved-parity-closure-and-runtime-pin-plan.md` |
| `1-21-frozen-story-1-20-evidence-integrity-repair` | 1.21 | done | `tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-frozen-story-1-20-evidence-integrity-repair-plan.md` |
| `2-1-rest-contract-seam-for-command-and-query-messages` | 2.1 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-rest-contract-seam-for-command-and-query-messages-plan.md` |
| `2-2-rest-api-generator-discovery-and-controller-emission` | 2.2 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-rest-api-generator-discovery-and-controller-emission-plan.md` |
| `2-3-sample-external-api-host-proof` | 2.3 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-sample-external-api-host-proof-plan.md` |
| `2-4-tenants-rest-contract-metadata-and-routes` | 2.4 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-tenants-rest-contract-metadata-and-routes-plan.md` |
| `2-5-dedicated-external-tenants-api-host` | 2.5 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-dedicated-external-tenants-api-host-plan.md` |
| `2-6-tenants-ui-client-library-alignment-and-ux-evidence` | 2.6 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-tenants-ui-client-library-alignment-and-ux-evidence-plan.md` |
| `2-7-pre-authorization-registration-and-provenance-correction` | 2.7 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-pre-authorization-registration-and-provenance-correction-plan.md` |
| `2-8-scoped-metadata-rich-projection-notifications` | 2.8 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-scoped-metadata-rich-projection-notifications-plan.md` |
| `2-9-generated-command-status-location-policy` | 2.9 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-generated-command-status-location-policy-plan.md` |
| `2-10-outbound-dapr-routing-header-ownership` | 2.10 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-outbound-dapr-routing-header-ownership-plan.md` |
| `2-11-query-provenance-consumption-in-generated-rest-and-tenants` | 2.11 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-query-provenance-consumption-in-generated-rest-and-tenants-plan.md` |
| `2-12-tenants-runtime-identity-adoption-and-package-mode-validation` | 2.12 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-tenants-runtime-identity-adoption-and-package-mode-validation-plan.md` |
| `2-13-dapr-notification-distribution-qualification` | 2.13 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-dapr-notification-distribution-qualification-plan.md` |
| `2-14-canonical-tenant-boundary-in-generated-and-tenants-hosts` | 2.14 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-canonical-tenant-boundary-in-generated-and-tenants-hosts-plan.md` |
| `2-15-messageid-only-command-status-identity` | 2.15 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-messageid-only-command-status-identity-plan.md` |
| `2-16-bounded-signalr-detail-metadata` | 2.16 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-bounded-signalr-detail-metadata-plan.md` |
| `2-17-generated-code-and-generator-build-quality` | 2.17 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-generated-code-and-generator-build-quality-plan.md` |
| `2-18-bind-conditional-queries-to-the-returned-representation` | 2.18 | done | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-bind-conditional-queries-to-the-returned-representation-plan.md` |
| `2-19-classify-and-redact-query-adapter-failures` | 2.19 | in-review | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-classify-and-redact-query-adapter-failures-plan.md` |
| `2-20-retire-gateway-command-status-correlation-fallback` | 2.20 | in-review | `tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-retire-gateway-command-status-correlation-fallback-plan.md` |
| `3-1-re-tier-live-sidecar-tests-from-the-release-gate` | 3.1 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-re-tier-live-sidecar-tests-from-the-release-gate-plan.md` |
| `3-2-harden-dapr-etag-timeout-for-integration-conditions` | 3.2 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-harden-dapr-etag-timeout-for-integration-conditions-plan.md` |
| `3-3-references-based-submodule-layout` | 3.3 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-references-based-submodule-layout-plan.md` |
| `3-4-aspire-security-resource-naming` | 3.4 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-aspire-security-resource-naming-plan.md` |
| `3-5-shared-package-catalog-and-source-package-reference-modes` | 3.5 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-shared-package-catalog-and-source-package-reference-modes-plan.md` |
| `3-6-manifest-driven-release-packaging` | 3.6 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-manifest-driven-release-packaging-plan.md` |
| `3-7-shared-workflow-caller-migration` | 3.7 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-shared-workflow-caller-migration-plan.md` |
| `3-8-workflow-reference-and-validation-safety` | 3.8 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-workflow-reference-and-validation-safety-plan.md` |
| `3-9-supply-chain-publishing-backlog` | 3.9 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-supply-chain-publishing-backlog-plan.md` |
| `3-10-generated-api-dapr-aspire-smoke-preflight` | 3.10 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-generated-api-dapr-aspire-smoke-preflight-plan.md` |
| `3-11-validated-central-package-catalog-refresh` | 3.11 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-validated-central-package-catalog-refresh-plan.md` |
| `3-12-multi-platform-eventstore-container-publishing-correction` | 3.12 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-multi-platform-eventstore-container-publishing-correction-plan.md` |
| `3-13-v3-94-1-deployed-runtime-evidence-disposition` | 3.13 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-v3-94-1-deployed-runtime-evidence-disposition-plan.md` |
| `3-14-corrective-oci-provenance-release` | 3.14 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-corrective-oci-provenance-release-plan.md` |
| `3-15-corrected-deployed-runtime-parity-closure` | 3.15 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-corrected-deployed-runtime-parity-closure-plan.md` |
| `3-16-latest-compatible-dependency-and-root-submodule-refresh` | 3.16 | in-progress | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-latest-compatible-dependency-and-root-submodule-refresh-plan.md` |
| `3-17-dapr-boundary-inventory-and-enforcement` | 3.17 | backlog | — |
| `3-18-public-surface-compatibility-baseline-and-release-gate` | 3.18 | backlog | — |
| `3-19-publication-authority-record-and-canonical-production-profile` | 3.19 | in-progress | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-publication-authority-record-and-canonical-production-profile-plan.md` |
| `3-20-consumer-removal-authority-manifest-and-validator` | 3.20 | backlog | — |
| `3-21-production-dapr-runtime-pin-and-durable-broker-qualification` | 3.21 | in-progress | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` |
| `3-22-bounded-qualification-evidence-production-and-admission` | 3.22 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-bounded-qualification-evidence-production-and-admission-plan.md` |
| `3-23-retire-bulky-qualification-evidence` | 3.23 | done | `tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-retire-bulky-qualification-evidence-plan.md` |
| `3-24-replace-mediatr-pipeline-in-eventstore-server-and-gateway` | 3.24 | backlog | — |
| `4-1-event-identity-and-duplicate-result-fidelity` | 4.1 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-event-identity-and-duplicate-result-fidelity-plan.md` |
| `4-2-resume-and-idempotency-integrity` | 4.2 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-resume-and-idempotency-integrity-plan.md` |
| `4-3-deterministic-replay-dispatch-and-serialization` | 4.3 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-deterministic-replay-dispatch-and-serialization-plan.md` |
| `4-4-committed-event-publication-recovery` | 4.4 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-committed-event-publication-recovery-plan.md` |
| `4-5-append-durability-race-evidence` | 4.5 | in-progress | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-durability-race-evidence-plan.md` |
| `4-6-global-position-sharding-spec-renegotiation` | 4.6 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-global-position-sharding-spec-renegotiation-plan.md` |
| `4-7-tenants-query-provenance-follow-up` | 4.7 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-tenants-query-provenance-follow-up-plan.md` |
| `4-9-trusted-admission-contract-and-protected-identity` | 4.9 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-trusted-admission-contract-and-protected-identity-plan.md` |
| `4-10-digest-directory-rotation-and-key-retirement` | 4.10 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-digest-directory-rotation-and-key-retirement-plan.md` |
| `4-11-admission-state-machine-and-current-fence-enforcement` | 4.11 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-admission-state-machine-and-current-fence-enforcement-plan.md` |
| `4-12-expiry-compaction-and-tombstone-retention` | 4.12 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-expiry-compaction-and-tombstone-retention-plan.md` |
| `4-13-legacy-admission-migration-and-fail-closed-reconciliation` | 4.13 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-legacy-admission-migration-and-fail-closed-reconciliation-plan.md` |
| `4-14-oq8-multi-host-production-evidence` | 4.14 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-oq8-multi-host-production-evidence-plan.md` |
| `4-15-oq8-platform-closure-and-handoff` | 4.15 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-oq8-platform-closure-and-handoff-plan.md` |
| `4-16-append-write-once-conformance-through-enforced-envelope` | 4.16 | in-progress | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md` |
| `4-17-oq8-governing-design-authority-import` | 4.17 | done | `tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-oq8-governing-design-authority-import-plan.md` |
| `5-1-infrastructure-failure-cache-clear` | 5.1 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-infrastructure-failure-cache-clear-plan.md` |
| `5-2-admin-endpoint-authorization-and-tenant-filters` | 5.2 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-admin-endpoint-authorization-and-tenant-filters-plan.md` |
| `5-3-production-authentication-guards-and-secret-stripping` | 5.3 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-production-authentication-guards-and-secret-stripping-plan.md` |
| `5-4-admin-surface-safety-hygiene` | 5.4 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-admin-surface-safety-hygiene-plan.md` |
| `5-5-internal-and-domain-service-trust-boundary` | 5.5 | in-progress | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md` |
| `5-6-apphost-component-loading-and-sidecar-argument-parity` | 5.6 | backlog | — |
| `5-7-production-dapr-component-and-acl-parity` | 5.7 | backlog | — |
| `5-8-runtime-topology-drift-tests` | 5.8 | backlog | — |
| `5-9-deployment-and-operator-documentation-alignment` | 5.9 | backlog | — |
| `5-10-reserved-system-tenant-provisioning-guard` | 5.10 | backlog | — |
| `5-11-shared-versioned-jwt-contract-and-all-host-conformance` | 5.11 | backlog | — |
| `5-12-route-and-idempotency-catalog-schema-codec-and-envelope` | 5.12 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-route-and-idempotency-catalog-schema-codec-and-envelope-plan.md` |
| `5-13-route-catalog-activation-and-topology-binding` | 5.13 | done | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-route-catalog-activation-and-topology-binding-plan.md` |
| `5-14-authenticated-fallback-and-dapr-framework-route-protection` | 5.14 | in-progress | `tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-authenticated-fallback-and-dapr-framework-route-protection-plan.md` |
| `5-15-isolate-tenant-and-global-admin-storage-indexes` | 5.15 | backlog | — |
| `6-1-folded-snapshot-frozen-spec` | 6.1 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-folded-snapshot-frozen-spec-plan.md` |
| `6-2-folded-snapshot-implementation` | 6.2 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-folded-snapshot-implementation-plan.md` |
| `6-3-projection-delivery-cost-and-sequence-guard-spec` | 6.3 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-projection-delivery-cost-and-sequence-guard-spec-plan.md` |
| `6-4-projection-cost-and-sequence-guard-implementation` | 6.4 | in-progress | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-projection-cost-and-sequence-guard-implementation-plan.md` |
| `6-5-event-versioning-and-upcasting-spec` | 6.5 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-event-versioning-and-upcasting-spec-plan.md` |
| `6-5a-event-contract-writer-and-migration-evidence-spec` | 6.5a | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-event-contract-writer-and-migration-evidence-spec-plan.md` |
| `6-5b-verified-read-replay-and-projection-spec` | 6.5b | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-verified-read-replay-and-projection-spec-plan.md` |
| `6-5c-publication-subscription-and-rollout-spec` | 6.5c | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-publication-subscription-and-rollout-spec-plan.md` |
| `6-5d-hold-lifecycle-resume-and-legacy-admission-spec` | 6.5d | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-hold-lifecycle-resume-and-legacy-admission-spec-plan.md` |
| `6-6-event-versioning-and-upcasting-implementation` | 6.6 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-event-versioning-and-upcasting-implementation-plan.md` |
| `6-7-aot-and-trimming-posture-reference` | 6.7 | done | `tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/story-aot-and-trimming-posture-reference-plan.md` |
| `7-1-delivery-contract-and-poison-handling` | 7.1 | in-progress | `tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-delivery-contract-and-poison-handling-plan.md` |
| `7-2-admin-claims-normalization` | 7.2 | backlog | — |
| `7-3-state-mutating-admin-audit` | 7.3 | backlog | — |
| `7-4-honest-deferred-admin-operations` | 7.4 | backlog | — |
| `7-5-shared-typed-admin-client` | 7.5 | backlog | — |
| `7-6-openbao-backed-dapr-secret-store` | 7.6 | backlog | — |
| `7-7-readiness-and-dapr-app-health` | 7.7 | backlog | — |
| `7-8-dapr-resiliency` | 7.8 | backlog | — |
| `7-9-immutable-production-images` | 7.9 | backlog | — |
| `7-10-integration-ci-recovery` | 7.10 | backlog | — |
| `7-11-persisted-state-evidence-and-read-back-helpers` | 7.11 | backlog | — |
| `7-12-fake-and-integration-test-reclassification` | 7.12 | backlog | — |
| `7-13-advisory-and-performance-workflow-hygiene` | 7.13 | backlog | — |
| `7-14-admin-shell-and-canonical-route-migration` | 7.14 | backlog | — |
| `7-15-gdpr-aggregate-erasure-backlog` | 7.15 | done | `tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-gdpr-aggregate-erasure-backlog-plan.md` |
| `7-16-admin-interactive-oidc-backlog` | 7.16 | done | `tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-admin-interactive-oidc-backlog-plan.md` |
| `7-17-aggregate-test-kit-backlog` | 7.17 | done | `tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-aggregate-test-kit-backlog-plan.md` |
| `7-18-rest-generator-hardening-backlog` | 7.18 | done | `tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-rest-generator-hardening-backlog-plan.md` |
| `7-19-admin-typed-client-and-evidence-state-integration` | 7.19 | backlog | — |
| `7-20-admin-accessibility-localization-and-responsive-conformance` | 7.20 | backlog | — |
| `7-21-crypto-shred-boundary-documentation-and-evidence` | 7.21 | backlog | — |
| `7-22-production-restore-posture-including-scheduler-state` | 7.22 | backlog | — |
| `7-23-preserve-stream-identity-and-committed-activity-counts` | 7.23 | backlog | — |
| `8-1-shared-payload-protection-security-spec-and-adr` | 8.1 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-shared-payload-protection-security-spec-and-adr-plan.md` |
| `8-2-payload-protection-contracts-and-golden-vectors` | 8.2 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-payload-protection-contracts-and-golden-vectors-plan.md` |
| `8-3-pdenc-v2-core-cryptographic-engine` | 8.3 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-pdenc-v2-core-cryptographic-engine-plan.md` |
| `8-4-compatibility-readers-and-mixed-history-routing` | 8.4 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-compatibility-readers-and-mixed-history-routing-plan.md` |
| `8-5-policy-and-key-lifecycle-mechanics` | 8.5 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-policy-and-key-lifecycle-mechanics-plan.md` |
| `8-6-azure-key-vault-production-adapter-conformance` | 8.6 | in-progress | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-azure-key-vault-production-adapter-conformance-plan.md` |
| `8-7-server-persistence-and-snapshot-integration` | 8.7 | in-progress | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-server-persistence-and-snapshot-integration-plan.md` |
| `8-8-package-and-release-integration` | 8.8 | backlog | — |
| `8-9-parties-dual-provider-parity` | 8.9 | backlog | — |
| `8-10-post-v2-write-rollback-rehearsal` | 8.10 | backlog | — |
| `8-11-g5-evidence-and-approval-closure` | 8.11 | backlog | — |
| `8-12-dapr-kubernetes-cryptography-and-wrapped-key-conformance` | 8.12 | done | `tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-dapr-kubernetes-cryptography-and-wrapped-key-conformance-plan.md` |
| `9-1-corrective-work-authorization-record-and-validator` | 9.1 | done | `tickets/epic-phase-4-gate-decisions-are-machine-enforced-and-approved-at-a-declared-assurance-level/tickets/story-corrective-work-authorization-record-and-validator-plan.md` |
| `9-2-phase-4-high-risk-gate-matrix-and-assurance-control` | 9.2 | done | `tickets/epic-phase-4-gate-decisions-are-machine-enforced-and-approved-at-a-declared-assurance-level/tickets/story-phase-4-high-risk-gate-matrix-and-assurance-control-plan.md` |
| `9-3-planning-baseline-manifest-and-drift-guard` | 9.3 | done | `tickets/epic-phase-4-gate-decisions-are-machine-enforced-and-approved-at-a-declared-assurance-level/tickets/story-planning-baseline-manifest-and-drift-guard-plan.md` |
| `9-4-stable-clause-ledger-and-all-clauses-validator` | 9.4 | done | `tickets/epic-phase-4-gate-decisions-are-machine-enforced-and-approved-at-a-declared-assurance-level/tickets/story-stable-clause-ledger-and-all-clauses-validator-plan.md` |
| `9-5-phase-4-mvp-coverage-manifest-and-validator` | 9.5 | done | `tickets/epic-phase-4-gate-decisions-are-machine-enforced-and-approved-at-a-declared-assurance-level/tickets/story-phase-4-mvp-coverage-manifest-and-validator-plan.md` |

## Compatibility references

The following tracked references outside the BMad store and runtime were found by literal source-folder search. Repository code, tests, CI and historical proof will not be edited by this migration.

- `.claude/settings.local.json:41`
- `.claude/settings.local.json:59`
- `.claude/settings.local.json:69`
- `.github/workflows/phase-4-gate-risk-matrix.yml:43`
- `.gitignore:461`
- `.gitignore:462`
- `.gitignore:463`
- `.gitignore:464`
- `.gitignore:465`
- `.gitignore:466`
- `README.md:164`
- `README.md:165`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:111`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:112`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:146`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:147`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:148`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:213`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:5`
- `docs/architecture/dapr-infrastructure-exceptions.yaml:88`
- `docs/architecture/g1-durable-task-scope-decision.md:104`
- `docs/architecture/g1-durable-task-scope-decision.md:9`
- `docs/architecture/oq8/README.md:45`
- `docs/concepts/architecture-overview.md:282`
- `docs/concepts/command-lifecycle.md:289`
- `docs/concepts/dapr-infrastructure-boundary.md:19`
- `docs/concepts/dapr-infrastructure-boundary.md:31`
- `docs/concepts/dapr-infrastructure-boundary.md:32`
- `docs/concepts/dapr-infrastructure-boundary.md:52`
- `docs/concepts/dapr-infrastructure-boundary.md:60`
- `docs/concepts/dapr-infrastructure-boundary.md:64`
- `docs/concepts/dapr-infrastructure-boundary.md:77`
- `docs/concepts/dapr-infrastructure-boundary.md:78`
- `docs/concepts/projection-delivery.md:62`
- `docs/concepts/projection-delivery.md:98`
- `docs/fr-traceability.md:183`
- `docs/fr-traceability.md:5`
- `docs/guides/configuration-reference.md:1039`
- `docs/guides/disaster-recovery.md:11`
- `docs/implementation/ext-conv-ai-1-eventstore-authority-handoff.md:3`
- `docs/implementation/ext-protection-1-delivery-2026-10-25-resumed.json:31`
- `docs/implementation/ext-protection-1-delivery-2026-10-25-resumed.json:36`
- `docs/implementation/ext-protection-1-delivery-2026-10-25-resumed.json:41`
- `docs/implementation/ext-protection-1-delivery-2026-10-25-resumed.json:59`
- `docs/implementation/ext-protection-1-delivery-2026-10-25-resumed.md:3`
- `docs/implementation/ext-protection-1-delivery-2026-10-25.json:31`
- `docs/implementation/ext-protection-1-delivery-2026-10-25.json:36`
- `docs/implementation/ext-protection-1-delivery-2026-10-25.md:5`
- `docs/implementation/ext-protection-1-delivery-2026-10-28.json:32`
- `docs/implementation/ext-protection-1-delivery-2026-10-28.json:52`
- `docs/implementation/ext-protection-1-delivery-2026-10-28.json:59`
- `docs/implementation/ext-protection-1-delivery-2026-10-28.json:653`
- `docs/implementation/ext-protection-1-delivery-2026-10-28.md:3`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:33`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:363`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:48`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:55`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:732`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.json:738`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-resumed.md:17`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-ec3.json:26`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-ec3.json:302`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-ec3.json:46`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-events.json:26`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-events.json:961`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-grammar.json:26`
- `docs/implementation/ext-protection-1-delivery-2026-10-29-verifier-grammar.json:606`
- `docs/implementation/ext-protection-1-delivery-2026-10-29.json:33`
- `docs/implementation/ext-protection-1-delivery-2026-10-29.json:351`
- `docs/implementation/ext-protection-1-delivery-2026-10-29.json:48`
- `docs/implementation/ext-protection-1-delivery-2026-10-29.json:55`
- `docs/implementation/ext-protection-1-delivery-2026-10-29.md:3`
- `docs/implementation/ext-protection-1-owner-acceptance.md:175`
- `docs/implementation/ext-protection-1-owner-acceptance.md:191`
- `docs/implementation/ext-protection-1-owner-acceptance.md:346`
- `docs/implementation/ext-protection-1-owner-acceptance.md:470`
- `docs/implementation/reserved-manifest-original-delivery-2026-10-27.md:15`
- `docs/implementation/reserved-manifest-original-delivery-2026-10-27.md:3`
- `docs/implementation/reserved-manifest-original-delivery-2026-10-27.md:47`
- `docs/implementation/reserved-manifest-original-delivery-2026-10-27.md:51`
- `docs/implementation/reserved-manifest-original-delivery-2026-10-27.md:53`
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md:21`
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md:39`
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md:413`
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md:58`
- `docs/implementation/story-3-21-kafka-bounded-investigation.md:21`
- `docs/operations/projection-delivery-v2-cutover.md:56`
- `docs/operations/projection-delivery-v2-cutover.md:57`
- `docs/reference/command-api.md:664`
- `docs/reference/problems/concurrency-conflict.md:26`
- `scripts/check-committed-files.sh:23`
- `scripts/check-deferred-work.py:158`
- `scripts/check-deferred-work.py:248`
- `scripts/validate-docs.ps1:50`
- `scripts/validate-docs.sh:68`
- `tests/Hexalith.EventStore.Admin.Mcp.Tests/Dw2McpProtocolGatesAtddTests.cs:14`
- `tests/Hexalith.EventStore.Admin.Server.Tests/Services/Dw2DebuggingTimeoutAtddTests.cs:18`
- `tests/Hexalith.EventStore.Admin.Server.Tests/Services/Dw2RemoteMetadataPerSurfaceAtddTests.cs:20`
- `tests/Hexalith.EventStore.Admin.UI.E2E/Dw5DialogAccessibilityBrowserAtddTests.cs:4`
- `tests/Hexalith.EventStore.Admin.UI.E2E/Dw5SidebarShortcutBrowserAtddTests.cs:4`
- `tests/Hexalith.EventStore.Admin.UI.E2E/Dw5TypeCatalogNavigationBrowserAtddTests.cs:4`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Components/Dw5DialogAccessibilityAtddTests.cs:6`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Components/Dw5FluentV5InvariantsAtddTests.cs:6`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Layout/Dw5SidebarShortcutAtddTests.cs:8`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Pages/Dw15TypeCatalogDisposalSafeNavigationAtddTests.cs:18`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Pages/Dw5TypeCatalogRenderLoopAtddTests.cs:14`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Pages/Dw5TypeCatalogUrlIdempotencyAtddTests.cs:15`
- `tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj:43`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionFixture.cs:197`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionFixture.cs:198`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionFixture.cs:199`
- `tests/Hexalith.EventStore.Sample.Tests/Counter/CounterAggregateTests.cs:156`
- `tests/Hexalith.EventStore.Server.Tests/Actors/Dw1DrainHardeningAtddTests.cs:26`
- `tests/Hexalith.EventStore.Server.Tests/Pipeline/SubmitCommandHandlerTests.cs:233`
- `tests/Hexalith.EventStore.Server.Tests/Projections/Dw1PollerCorruptionAtddTests.cs:18`
- `tests/Hexalith.EventStore.Server.Tests/Projections/Dw1ProjectionDeliveryAtddTests.cs:26`
- `tests/Hexalith.EventStore.Sharding.Tests/README.md:198`
- `tests/Hexalith.EventStore.Sharding.Tests/README.md:290`
- `tools/ext_protection_1.py:2449`
- `tools/publication_authority.py:27`
- `tools/tests/test_check_committed_files.py:177`
- `tools/tests/test_check_committed_files.py:82`
- `tools/tests/test_oq8_governing_design.py:22`
- `tools/tests/test_oq8_governing_design.py:26`
- `tools/tests/test_oq8_governing_design.py:27`
- `tools/tests/test_oq8_governing_design.py:28`
- `tools/validate-oq8-governing-design.py:28`
- `tools/validate-oq8-governing-design.py:31`
- `tools/validate-oq8-governing-design.py:32`
- `tools/validate-oq8-governing-design.py:33`

## Verification before cutover

- Reconcile every source file as moved, archived or intentionally left in place, using the verified backup as the source inventory.
- Check epic and entry IDs, traceability, all 147 statuses, v6-key round trips, recorded baseline provenance and unchanged archived inputs.
- Run the v7 ticket CLI for board status and ticket lookup. Check live references and compare compatibility paths and pinned bytes against the backup.
- Run the deferred-work validator and BMAD Loop preflight against the converted queue. Report pre-existing failures separately and do not start a Loop run.
- Verify retired skills are gone, the v7 runtime is current, and no unrelated files or submodules changed.

## Results and verification

- Board: nine epics and 147 tickets. The v7 status report matches the old sprint exactly: 101 done, 33 planned, 11 in progress, and two in review.
- Source accounting: 20,496 files accounted for. The migration mapped 567 paths; 122 archive and ledger targets matched the backup byte for byte, and 200 compatibility paths still expose the original bytes. Unmapped files remain at their original paths, including ignored evidence and TEA outputs.
- Traceability: the ticket CLI reports clean coverage for 56 requirement IDs across all nine epics. It loads the board with no errors and verifies status, unique IDs and story-to-plan joins. Story 4.8 remains archived-only.
- Historical authority: the OQ8 governing-design availability check and its 111 focused tests passed. Repository code, workflow rules, their original input paths, and content-bound source files were preserved.
- Ledger: the legacy compatibility link and canonical initiative ledger both passed the deferred-work checker with identical counts. Existing advisory records were left unchanged.
- Setup: pinned BMAD 7.2.0 runtime is current. The cleanup removed 34 retired skill IDs (102 local copies), their obsolete command wrappers, the classic installer records, stale configuration and tracked render cache. It did not touch global skills.
- Loop: policy now uses the v7 ticket queue and the local active initiative is `initiative-eventstore`. Final read-only clean-checkout preflight output is kept locally in `.artifacts/bmad-v7-migration/loop-preflight-final.json`. No unattended run was started.
- Config cleanup also created the ignored runtime-only backup `.v6-v7-migration-backup-20261204-1934/`. Keep both backups until the cutover has been accepted.

### Historical exceptions

- The retired v6 plan states below disagreed with the old board. The v7 plan uses the board state and preserves the source text.
  - `1-10-tenants-projection-and-event-consumer-adoption`: source record `blocked`, authoritative board mapped to `done`.
  - `3-13-v3-94-1-deployed-runtime-evidence-disposition`: source record `in-progress`, authoritative board mapped to `done`.
  - `3-19-publication-authority-record-and-canonical-production-profile`: source record `done`, authoritative board mapped to `in-progress`.
  - `5-4-admin-surface-safety-hygiene`: source record `in-review`, authoritative board mapped to `done`.
- No baseline revision was invented for the 96 plans whose source did not provide one: `1-2-domain-query-routing-and-response-provenance`, `1-4-deterministic-read-model-testing-fake`, `1-8-sample-domain-centric-adoption`, `1-9-tenants-query-and-read-model-adoption`, `1-10-tenants-projection-and-event-consumer-adoption`, `1-12-domainservice-packaging-and-governance`, `1-13-projection-and-query-sdk-owner-parity-proof`, `1-14-read-model-and-projection-checkpoint-erasure`, `1-15-coordinated-read-model-batch-writes`, `1-16-complete-projection-freshness-lifecycle`, `1-17-asynchronous-multi-projection-dispatch`, `1-18-projection-handler-delivery-idempotency`, `1-19-correct-paged-rebuild-and-replay-equivalence`, `1-21-frozen-story-1-20-evidence-integrity-repair`, `2-4-tenants-rest-contract-metadata-and-routes`, `2-5-dedicated-external-tenants-api-host`, `2-6-tenants-ui-client-library-alignment-and-ux-evidence`, `2-7-pre-authorization-registration-and-provenance-correction`, `2-9-generated-command-status-location-policy`, `2-10-outbound-dapr-routing-header-ownership`, `2-11-query-provenance-consumption-in-generated-rest-and-tenants`, `2-12-tenants-runtime-identity-adoption-and-package-mode-validation`, `2-13-dapr-notification-distribution-qualification`, `2-14-canonical-tenant-boundary-in-generated-and-tenants-hosts`, `2-15-messageid-only-command-status-identity`, `2-16-bounded-signalr-detail-metadata`, `2-17-generated-code-and-generator-build-quality`, `2-18-bind-conditional-queries-to-the-returned-representation`, `2-19-classify-and-redact-query-adapter-failures`, `2-20-retire-gateway-command-status-correlation-fallback`, `3-1-re-tier-live-sidecar-tests-from-the-release-gate`, `3-2-harden-dapr-etag-timeout-for-integration-conditions`, `3-3-references-based-submodule-layout`, `3-5-shared-package-catalog-and-source-package-reference-modes`, `3-7-shared-workflow-caller-migration`, `3-8-workflow-reference-and-validation-safety`, `3-9-supply-chain-publishing-backlog`, `3-10-generated-api-dapr-aspire-smoke-preflight`, `3-12-multi-platform-eventstore-container-publishing-correction`, `3-13-v3-94-1-deployed-runtime-evidence-disposition`, `3-14-corrective-oci-provenance-release`, `3-15-corrected-deployed-runtime-parity-closure`, `3-16-latest-compatible-dependency-and-root-submodule-refresh`, `3-19-publication-authority-record-and-canonical-production-profile`, `3-21-production-dapr-runtime-pin-and-durable-broker-qualification`, `3-22-bounded-qualification-evidence-production-and-admission`, `3-23-retire-bulky-qualification-evidence`, `4-1-event-identity-and-duplicate-result-fidelity`, `4-2-resume-and-idempotency-integrity`, `4-3-deterministic-replay-dispatch-and-serialization`, `4-4-committed-event-publication-recovery`, `4-5-append-durability-race-evidence`, `4-9-trusted-admission-contract-and-protected-identity`, `4-10-digest-directory-rotation-and-key-retirement`, `4-11-admission-state-machine-and-current-fence-enforcement`, `4-12-expiry-compaction-and-tombstone-retention`, `4-13-legacy-admission-migration-and-fail-closed-reconciliation`, `4-14-oq8-multi-host-production-evidence`, `4-15-oq8-platform-closure-and-handoff`, `4-16-append-write-once-conformance-through-enforced-envelope`, `4-17-oq8-governing-design-authority-import`, `5-1-infrastructure-failure-cache-clear`, `5-4-admin-surface-safety-hygiene`, `5-5-internal-and-domain-service-trust-boundary`, `5-12-route-and-idempotency-catalog-schema-codec-and-envelope`, `5-13-route-catalog-activation-and-topology-binding`, `5-14-authenticated-fallback-and-dapr-framework-route-protection`, `6-1-folded-snapshot-frozen-spec`, `6-2-folded-snapshot-implementation`, `6-3-projection-delivery-cost-and-sequence-guard-spec`, `6-4-projection-cost-and-sequence-guard-implementation`, `6-5-event-versioning-and-upcasting-spec`, `6-5a-event-contract-writer-and-migration-evidence-spec`, `6-5b-verified-read-replay-and-projection-spec`, `6-5c-publication-subscription-and-rollout-spec`, `6-5d-hold-lifecycle-resume-and-legacy-admission-spec`, `6-6-event-versioning-and-upcasting-implementation`, `6-7-aot-and-trimming-posture-reference`, `7-1-delivery-contract-and-poison-handling`, `7-15-gdpr-aggregate-erasure-backlog`, `7-16-admin-interactive-oidc-backlog`, `7-17-aggregate-test-kit-backlog`, `7-18-rest-generator-hardening-backlog`, `8-1-shared-payload-protection-security-spec-and-adr`, `8-2-payload-protection-contracts-and-golden-vectors`, `8-3-pdenc-v2-core-cryptographic-engine`, `8-4-compatibility-readers-and-mixed-history-routing`, `8-5-policy-and-key-lifecycle-mechanics`, `8-6-azure-key-vault-production-adapter-conformance`, `8-7-server-persistence-and-snapshot-integration`, `8-12-dapr-kubernetes-cryptography-and-wrapped-key-conformance`, `9-1-corrective-work-authorization-record-and-validator`, `9-2-phase-4-high-risk-gate-matrix-and-assurance-control`, `9-3-planning-baseline-manifest-and-drift-guard`, `9-4-stable-clause-ledger-and-all-clauses-validator`, `9-5-phase-4-mvp-coverage-manifest-and-validator`.
- The local link-diagnostics log lists unresolved historical Markdown links in 54 files (including paths to retired tooling, external repository history and untracked evidence). Current initiative and epic source/companion files resolve. The migration did not fabricate missing files.
