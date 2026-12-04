---
title: 'Architecture Reviewer Gate — Reality & Technology Verification (2026-11-29)'
date: '2026-11-29'
lens: 'Reality & Technology Verification'
target: '_bmad-output/initiative-eventstore/architecture-eventstore-2026-07-05/architecture-eventstore-2026-07-05.md'
target_real_path: '_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md'
repo_head: '21c2453791c309aad5898bdff18d6e7055610d3d'
builds_submodule: '388e2f73887dbac852fac21cd7f917ef38726eab (v6.11.0)'
tenants_submodule: 'b5cce6f814e692f41c7c91ff6adbe6626d19fb38 (v8.1.1-17-gb5cce6f8)'
verdict: 'REVISE BEFORE FINALIZING'
---

# Architecture Spine Review — Reality & Technology Verification (2026-11-29)

## Verdict

**REVISE BEFORE FINALIZING (1 Critical, 3 High, 2 Medium, 2 Low).** While core runtime/codebase facts (`global.json`, `net11.0`, Dapr `1.19.2`/`1.19.1` catalog pins, OpenBao comparator floor `2.7.1`/`2.6.4`, actor execution-context gaps, 14-package inventory, `4.2.0` API compatibility baseline, and `deploy/` contradictions) match the brownfield repository, finalizing the spine as written would lock in **immediate factual drift** against the approved `2026-11-29` readiness-decisions proposal (`Path C1` superseding the Dapr `1.20 RC` wait, plus `OR6`/`OR21`/`OR30` dispositions), stale `Stack` revisions and `FrontComposer` version (`6.0.1` vs `6.3.0`), undisclosed `AD-34` exception package drift, unaligned validator behavior in `tools/publication_authority.py` and `ProductionProfileValidator.cs`, and a stale `AD-36` resource-binding statement.

---

## Findings

### [CRITICAL] F-1 — Spine (`AD-5`, `AD-24`, `AD-26`, `AD-34`, and Gate Rows `L597`, `L602`, `L612`, `L615`) Conflicts With Approved `2026-11-29` Owner Decisions (`sprint-change-proposal-2026-11-29-readiness-decisions.md`) and Updated Story Specs

- **Spine assertions:**
  - `L612` (`NFR7 class (c) append race (AD-5)` — newly added in the `2026-11-29` working-tree edit): asserts `G-APPEND` is `"(externally gated on upstream Dapr 1.20 RC for mandatory atomic conflict protection)"` and retains the `2026-11-01` in-`daprd` HMAC erasure-verifier custody extension (`AD-5` `L172`, `AD-24` `L337`, `AD-26` `L377`).
  - `L597` (`MediatR license posture`): states `"Before release, bind the package identity, bundled license, affected packages and product owner's disposition to the actual candidate (OR30)."`
  - `L602` (`Command-status identity`): states `"Story 2.15 is in review... API, consumer and architecture owners decide the direct GET compatibility policy under OR21."`
  - `L615` (`Native AOT and trimming posture`): states `"OR6 requires owner re-attestation of the current posture-page digest or reopening the story before G-NFR18."`
- **Verified repository reality (working tree `2026-11-29`):**
  - `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29-readiness-decisions.md` (`status: approved`, `approved: '2026-11-29'`) records explicit owner approval of four decisions already being applied to the owning story specs:
    1. **Story `4.16` / `G-APPEND` (`spec-4-16-append-write-once-conformance-through-enforced-envelope.md:282-291`):** Supersedes `2026-11-25` Decision D1 (Path A / Dapr `1.20 RC` wait; `dapr/dapr#11244` kept as future reference only) and selects **Path C1** — PostgreSQL PL/pgSQL immutability + `AggregateMetadata.StateRevision` CAS trigger owned by Platform's DBA role plus Stories `5.6`/`5.7` DB role separation under an explicit **AD-34** exception, retiring the in-`daprd` HMAC erasure-capability verifier. Routed explicitly to `bmad-architecture` to amend `AD-5`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml`.
    2. **Story `2.15` / `OR21` (`spec-2-15-messageid-only-command-status-identity.md:5,190-193`):** Frontmatter is now `status: 'done'` (closed `2026-11-29`), and the gateway `GET /api/v1/commands/status/{messageId}` correlation fallback retirement is scheduled in new Story `2.20`. (Note: `sprint-status.yaml:100` still shows `2-15: review` until `P-11` lands.)
    3. **Story `6.7` / `OR6` (`spec-6-7-aot-and-trimming-posture-reference.md:141-142`):** Records `2026-11-29` `single-maintainer-attested` owner re-review of `docs/reference/aot-and-trimming-posture.md` at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61`, closing `OR6` and `G-NFR18`.
    4. **MediatR / `OR30` (`sprint-change-proposal-2026-11-29-readiness-decisions.md:330,339`):** Owner decided to replace `MediatR` (`15.0.0`, RPL-1.5 / commercial) in `Hexalith.EventStore`, `Gateway`, and `Server` via new Story `3.24` (coordinated with Story `3.18` SemVer-major classification).
- **Required fix:** Reconcile `AD-5`, `AD-24`, `AD-26`, `AD-34`, `docs/architecture/dapr-infrastructure-exceptions.yaml`, and gate rows `L597`, `L602`, `L612`, and `L615` with the approved `2026-11-29` readiness-decisions proposal before marking the spine `final` (or explicitly sequence the Path C1 amendment before finalization so `architecture.md` does not ship already contradicting `spec-4-16`, `spec-2-15`, and `spec-6-7`).

---

### [HIGH] F-2 — Stack Table Cites Stale EventStore/Builds Revisions and an Outdated `FrontComposer` Pin (`6.0.1` vs `6.3.0`), and Omits the `1.19.2` Qualification Lock

- **Spine assertions (`Stack`, `L470-L488`):**
  - `L470`: `"The table distinguishes EventStore df5dc226a and its recorded Builds revision e303acd8 from the refreshed Builds checkout e1380b81."`
  - `L478`: `"CommunityToolkit Aspire DAPR | 17.0.0-beta.1078 (recorded), 17.0.0-preview.1.261120-0454 (refreshed)"`
  - `L479`: `"Dapr runtime / CLI | Builds catalog 1.19.2 / 1.19.1 | Story 3.21 records a separate 1.19.1 qualification lock. The historical default lock is 1.18.7."`
  - `L484`: `"FrontComposer / Fluent UI | 6.0.1 / 5.1.0 | Catalog pins for the Blazor UI"`
- **Verified repository reality:**
  - EventStore `HEAD` is `21c245379` (with tag `v5.7.1` at `cc768bd17`), and `git submodule status references/Hexalith.Builds` is `388e2f73887dbac852fac21cd7f917ef38726eab` (`v6.11.0`) — neither `e303acd8` nor `e1380b81`.
  - In `references/Hexalith.Builds/Props/Directory.Packages.props` at `388e2f73`:
    - `HexalithFrontComposerVersion` (`L31`) is **`6.3.0`**, NOT `6.0.1`.
    - `HexalithAspireHostingDaprVersion` (`L39`) is **`17.0.0-preview.1.261120-0454`** (single active pin; `17.0.0-beta.1078` is no longer the recorded catalog pin).
    - `HexalithEventStoreVersion` (`L27`) is **`5.7.0`**.
  - In `deploy/dapr/qualification/`, Story `3.21` now also tracks **`runtime-lock-1.19.2.json`** and **`runtime-lock-1.19.2-platform-config-v1.json`** (added `2026-11-25`/`2026-11-26`, non-promoting preparation profile), alongside historical `runtime-lock-1.19.1*.json` and `runtime-lock.json` (`1.18.7`). `L479` omits the `1.19.2` qualification locks.
- **Required fix:** Update the Stack preamble to EventStore `21c245379` and Builds `388e2f73` (`v6.11.0`), correct `FrontComposer` to `6.3.0`, remove the obsolete `17.0.0-beta.1078` split for `CommunityToolkit.Aspire.Hosting.Dapr`, and note `runtime-lock-1.19.2*.json` on `L479`.

---

### [HIGH] F-3 — `AD-34` Accepted-Exception Register Has Undisclosed Package-Version Drift Against `Directory.Packages.props`

- **Spine assertions (`AD-34`, `L429`, `L431`; `Implementation Status`, `L604-L605`):**
  - `L429`: `"it is keyed by profile and bound to the Builds gitlink, so a gitlink change that alters a bound version fails the Story 3.17 guard until requalified."`
  - `L431`: `"The register retains two existing scoped decisions: signalr-replica-distribution (Story 2.13, owner decision 2026-10-25) and payload-production-key-operations (Story 8.6, owner decision 2026-11-03 with its exact correction/diagnostic limits). Their purposes, allowed paths, credentials and review/removal triggers remain those of the register..."`
- **Verified repository reality:**
  - Both entries in `docs/architecture/dapr-infrastructure-exceptions.yaml` (last updated `2026-11-03`) bind older versions than the current `references/Hexalith.Builds/Props/Directory.Packages.props` (`388e2f73` / `v6.11.0`):
    1. **`signalr-replica-distribution`** (`L76-L80`): pins `Microsoft.AspNetCore.SignalR.StackExchangeRedis` **`10.0.13`** and `tested_redis_server: 6.2.21`. Its own `review_removal_trigger` (`L96-L98`) requires a new decision on *"Any change to the allowed paths, package version, configuration keys, Redis server major version..."*. Current `Directory.Packages.props` pins `Microsoft.AspNetCore.SignalR.StackExchangeRedis` to **`11.0.0`** (`L399`) and `HexalithRedisImageTag` to **`7.4-alpine`** (`L44`).
    2. **`payload-production-key-operations`** (`L126-L129`): pins `Azure.Core` **`1.64.0`** (`Azure.Identity 1.21.0`, `Azure.Security.KeyVault.Keys 4.10.2`). Current `Directory.Packages.props` (`L321`) pins `Azure.Core` to **`1.65.0`**.
- **Required fix:** Flag this active version drift in `AD-34` (`L431`) / `L604-L605` so Story `3.17` (and Story `2.13` / `8.6` re-review triggers) explicitly track the `10.0.13 -> 11.0.0` (SignalR Redis), `6.2.21 -> 7.4-alpine` (Redis image), and `1.64.0 -> 1.65.0` (`Azure.Core`) bumps rather than treating the `2026-11-03` register pins as synchronized.

---

### [HIGH] F-4 — Validator Code and Workflow Files Still Diverge From the Spine's `2026-11-29` Governance Simplification and `AD-26` Kafka-Only Decision

- **Spine assertions:**
  - `AD-11` (`L233`, `L237`), `AD-12` (`L245`), `AD-26` (`L375`, `L377`), `Implementation Status` (`L586`, `L598`): assert `owner-role-registry.json`, the 24-hour post-push cooldown, JSON issue-comment approvals, and `.github/workflows/phase-4-*.yml` seal workflows are retired, while `tools/validate-publication-authority.py` returns `FAIL` (`authority: unproven`, `seal: null`).
  - `AD-26` (`L373`, `L377`): ratifies **Kafka** as the sole MVP durable broker (`RabbitMQ` deferred until separately qualified).
- **Verified repository reality:**
  1. **`tools/publication_authority.py` still enforces retired Phase 4 controls:** Running `python3 tools/validate-publication-authority.py evaluate` exits `1` with `result: "FAIL"`, `authority: "unproven"`, `seal: null` (matching `L233`/`L598`), **however** commit `0eaa531ad` inlined the retired controls into `tools/publication_authority.py` instead of retiring them:
     - `REGISTRY = "_bmad-output/implementation-artifacts/owner-role-registry.json"` (`L28`, `L207`) references a file **deleted** in `0eaa531ad` (`ls` confirms it no longer exists).
     - `WINDOW_SECONDS = 24 * 60 * 60` (`L41`, `L402`) still enforces the retired 24-hour cooldown (`AUTHENTICATION_WINDOW`).
     - `validate_record` (`L202-L205`) still mandates GitHub issue `comment_id`/`body_sha256` JSON comment approvals.
     - `FIXED_MISSING` (`L43-L48`) still emits `AD26_RATIFICATION_VERIFIER_UNAVAILABLE`, `CORRECTIVE_AUTHORIZATION_VERIFIER_UNAVAILABLE`, `SEALED_PREDECESSOR_VERIFIER_UNAVAILABLE`, and `AUTHENTICATED_DEDICATED_CONSUMPTION_REQUIRED`.
  2. **All 8 `.github/workflows/phase-4-*.yml` files are still present in `.github/workflows/`** (`phase-4-consumer-removal.yml`, `phase-4-gate-risk-matrix.yml`, `phase-4-high-risk-gate-pass.yml`, `phase-4-high-risk-nfr-story-done.yml`, `phase-4-production-promoted.yml`, `phase-4-readiness.yml`, `phase-4-release-available.yml`, `phase-4-transition-fixtures.yml`), because they are `Hexalith.CiCd`-owned and awaiting the separate `Hexalith.CiCd` removal PR (`sprint-change-proposal-2026-11-29.md` §4.4).
  3. **`ProductionProfileValidator.cs` does not yet enforce the `AD-26` Kafka-only target:**
     - `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs:175-177` only validates `brokerComponent.Type?.StartsWith("pubsub.", StringComparison.Ordinal) == true` (accepting `pubsub.rabbitmq`, `pubsub.redis`, etc., not just `pubsub.kafka`).
     - `ProductionProfileValidator.cs:286` allows endpoint URI schemes `https`, `grpcs`, `postgresql`, `amqps`, `rediss` — carrying `amqps`/`rediss` with no dedicated Kafka scheme.
- **Required fix:** Note explicitly in `Implementation Status` (`L586`, `L589`, `L598`) that: (a) Story `3.19` must update `tools/publication_authority.py` to remove its dangling `owner-role-registry.json`, 24-hour window, issue-comment, and `SEALED_PREDECESSOR` checks and align `ProductionProfileValidator.cs` with the Kafka-only broker rule and endpoint scheme, and (b) `.github/workflows/phase-4-*.yml` removal is pending the `Hexalith.CiCd` PR.

---

### [MEDIUM] F-5 — `AD-36` Resource-Binding Prose (`L447`) Contradicts Implemented `ServiceDefaults` Code and the Spine's Own Status Row (`L592`)

- **Spine assertions:**
  - `AD-36` (`L447`): `"Only the AD-10 symmetric mode, never admitted in Production, can bind projection provenance today, and trusted-effect delegation has no production token provider, so both families stay non-production until an owner-approved binding-capable issuer exists."`
  - `Implementation Status` (`L592`): `"Projection-change PubSub is non-production (Direct default per AD-8) until an OIDC authority is enrolled for authorization_details; ... Story 5.5's review is pending"`
- **Verified repository reality:**
  - `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.cs:62-73,137-148` and `JwtWorkloadAssertionIssuer.ResourceBindings.cs:10-67` **already implement** authority-mode RFC 9396 `authorization_details` bound-assertion acquisition and strict client-side validation (`EnableResourceBindingRequests = true`).
  - `src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadBindingAuthority.cs:13-88` and `WorkloadBindingAuthorityExtensions.cs:71-76` **already implement** an RSA-signing bound-assertion authority advertising `authorization_details_types_supported = [WorkloadAuthorizationDetails.Profile]`.
  - Therefore `L447`'s statement that *"Only the AD-10 symmetric mode ... can bind projection provenance today"* is factually stale against the codebase; `L592`'s statement (*"until an OIDC authority is enrolled for `authorization_details`"*) accurately reflects the actual gap (no enrolled/provisioned production authority yet).
- **Required fix:** Align `AD-36` `L447` with `L592` and the `ServiceDefaults` implementation: EventStore implements the opt-in `authorization_details` client/authority profile (`EnableResourceBindingRequests`), while both resource-bound families remain non-production until a production OIDC authority is enrolled and bound in `deploy/dapr/production-profile.yaml`.

---

### [MEDIUM] F-6 — `AD-36` / `L595` Overstates Provider-Neutrality of Global-Administrator Bootstrap Consumption

- **Spine assertion (`Implementation Status`, `L595`):**
  - `"EventStore's provider-neutral OIDC workload-issuer contract (confidential service-account-only clients, per-audience and per-operation optional scopes, lifetime ceiling) is implemented in Story 5.5, while no production OIDC authority is provisioned or bound into deploy/dapr/production-profile.yaml yet; local global-administrator bootstrap is Development-only | EventStore maintainer (Stories 5.5, 5.11): owns the standard OIDC workload-issuer/validator contract, host conformance, and bootstrap-credential consumption."`
- **Verified repository reality:**
  - EventStore's **workload-assertion issuer** (`src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.cs` + `WorkloadAssertionIssuerOptions.cs`) **is** provider-neutral OIDC (discovers token endpoint from OIDC metadata, uses `client_credentials`, requests `eventstore-audience.<aud> eventstore-operation.<op>`, verifies single `aud` and `eventstore:operation`, enforces lifetime cap).
  - However, **global-administrator bootstrap credential consumption** lives in `references/Hexalith.Tenants/src/Hexalith.Tenants/Bootstrap/TenantBootstrapCredentialProvider.cs:89,103-114` (at Tenants `b5cce6f8`) and **still hardcodes the Keycloak-specific path** `/protocol/openid-connect/token` with `grant_type=password` (ROPC) — matching `spec-5-5` deferred finding `D-5` (`spec-5-5:470`: *"Non-Keycloak authorities cannot bootstrap"*).
- **Required fix:** Note in `L595` that while EventStore's workload-assertion issuer is provider-neutral OIDC, `Tenants`'s authority-mode `TenantBootstrapCredentialProvider` currently retains the deferred Keycloak-path ROPC path (`spec-5-5` `D-5`) and requires provider-neutral OIDC discovery/token acquisition before non-Keycloak production bootstrap.

---

### [LOW] F-7 — Minor Naming Collision and Provenance Notes

1. **McpCli `Story 5.11` banner collision (`L92`):** The top callout still reads `"(Story 5.11 candidate)"` without naming **McpCli**, colliding with EventStore's own Story `5.11` (`5-11-shared-versioned-jwt-contract-and-all-host-conformance`) referenced at `L591` and `L595` (previously identified as Conflict C1 in `sprint-change-proposal-2026-11-25.md`).
2. **Symlink relative-link portability:** `_bmad-output/initiative-eventstore/architecture-eventstore-2026-07-05/architecture-eventstore-2026-07-05.md` is a symlink to `../../architecture.md`. All 25 local file links resolve cleanly from `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` (0 broken links), whereas tools resolving relative paths from the symlink's logical directory (`architecture/architecture-eventstore-2026-07-05/`) cannot resolve them. Keep tooling pointed at `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` (or normalize links if logical-path resolution is required).

---

## Verified Accurate Claims (Reality-Checked Against Repo)

The following spine claims were directly verified against the brownfield repository and **match reality**:

| Spine area | Verified repository evidence | Result |
| --- | --- | --- |
| `.NET SDK` & test runner (`L474`) | `global.json`: `11.0.100`, `rollForward: latestPatch`, `runner: Microsoft.Testing.Platform` | Match |
| Target framework (`L475`) | `Directory.Build.props:60`: `<TargetFramework>net11.0</TargetFramework>` | Match |
| Core catalog pins (`L476-L487`, except `FrontComposer` & `CommunityToolkit`) | `references/Hexalith.Builds/Props/Directory.Packages.props`: ASP.NET Core/SignalR `11.0.0`, Aspire `17.0.0`, Keycloak `17.0.0-preview.1.26567.5`, Dapr runtime `1.19.2` / CLI `1.19.1` / SDK `1.19.1`, MediatR `15.0.0`, FluentValidation `12.2.0`, Fluent UI `5.1.0`, OpenTelemetry `1.21.0`, CodeCoverage `18.12.0`, xUnit v3 `4.0.3`, Shouldly `4.3.0`, NSubstitute `6.2.0` | Match |
| OpenBao comparator floor (`L482`) | `ProductionProfileValidator.cs:501-502`: `version >= 2.7.1 \|\| (2.6 && >= 2.6.4)`; `deploy/dapr/production-profile.yaml` and `deploy/dapr/openbao-secret-contract.yaml` absent | Match |
| Dapr runtime floor (`L377`) | `ProductionProfileValidator.cs:132`: `floor >= new Version(1, 18, 3)` | Match |
| `production-profile-v2.md` description (`L598`) | `docs/architecture/production-profile-v2.md`: v2 closed grammar with `environment`/`cluster`/`node`/`namespace` scopes, v1 strict decoder preserved | Match |
| `UseNuGetDeps=false` build discrepancy (`L229`) | `Directory.Build.props:49`: still maps unset `UseHexalithProjectReferences` + `UseNuGetDeps=false` to `true` | Match |
| Package inventory & PayloadProtection packability (`L220`, `L515`) | `tools/release-packages.json`: exactly 14 packages; `Hexalith.EventStore.PayloadProtection` & `.AzureKeyVault` both exist with `<IsPackable>false</IsPackable>` | Match |
| `ReleaseEvidenceCodec` absence (`L231`, `L596`) | Absent from `references/Hexalith.Builds` at `388e2f73`; `validate-publication-authority.py evaluate` emits `RELEASE_EVIDENCE_CODEC_UNAVAILABLE` | Match |
| `G-COMPAT` baseline (`L600`) | `tools/verify-release-api-compatibility.py:35,437`: compares all 14 package families against signed `4.2.0` baselines | Match |
| OQ8 governing-design validator & README (`L356`, `L603`) | `python3 tools/validate-oq8-governing-design.py` exits `0` (`1a55b0302e91233e...`); `docs/architecture/oq8/README.md:40-42` still carries the pending-CI sentence (even after `0eaa531ad` appended the 2026-11-29 note) | Match |
| `statestore` scoping (`L587`) | `deploy/dapr/statestore-postgresql.yaml:34-36` scopes to `eventstore` & `eventstore-admin`; `src/Hexalith.EventStore.AppHost/DaprComponents/statestore.yaml:41-53` sets `keyPrefix: none` and scopes to `eventstore`, `eventstore-admin`, and `tenants` | Match |
| Actor execution contexts & digest ring (`L588`) | `AggregateActor.GetEventsAsync(long fromSequence)` (`AggregateActor.cs:2146`) and `ETagActor.RegenerateAsync()` (`ETagActor.cs:30`) take no execution context; `SourceProofBootstrapAuthority` and `AggregateActor` still use `IdempotencyDigestKeyRing` | Match |
| Story `3.21` Kafka-only successor & candidate-02 status (`L373`, `L589`) | `spec-3-21:40-59,142,226-233`: `2026-11-26` Kafka-only decision (12 Kafka vectors required; RabbitMQ deferred), candidate-02 technical `FAIL` at `20/24` with 5 historical guarantees open, `sprint-status.yaml:154` `in-progress` | Match |
| Story `5.5` status & OIDC issuer contract (`L592`, `L595`) | `spec-5-5:5,8,580-582` (`in-progress`, `step-04-review-pending`), `sprint-status.yaml:212` (`in-progress`); `JwtWorkloadAssertionIssuer.cs` implements scoped client-credentials contract | Match |
| `JwtBearerAuthenticationContract` & Tenants API (`L208`, `L591`) | `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.cs:14` exists; `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/ProductionApiAuthentication.cs:41,52` consumes it in Production | Match |
| Admin `CorrelationIdMiddleware` GUID check (`L602`) | `src/Hexalith.EventStore.Admin.Server.Host/Middleware/CorrelationIdMiddleware.cs:16`: uses `Guid.TryParse`, replacing valid ULIDs | Match |
| `Deployment-guide contradictions` (`L617`) | `deploy/README.md:254` (`daprd:1.18.0`), `docs/guides/deployment-kubernetes.md:143` (`1.14.4`), `docs/guides/deployment-docker-compose.md:226,294` (`latest`), `deploy/dapr/statestore-postgresql.yaml:27` & `pubsub-kafka.yaml:99` (`{env:...}`) | Match |
| `dapr-infrastructure-inventory.yaml` absence (`L431`, `L604`) | Confirmed absent (`docs/architecture/dapr-infrastructure-inventory.yaml` does not exist; Story `3.17` is `backlog`) | Match |
| Story tracker statuses (`2.14`, `2.18`, `3.19`, `3.21`, `4.16`, `5.5`, `5.12`, `5.13`, `5.14`, `6.4`, `6.6`, `8.6`, `8.7`, `8.12`, `Epic 9`) | Match `sprint-status.yaml` (except `2.15`, `4.6`, `6.7`/OR6, and `4.16` Path C1 being superseded by `sprint-change-proposal-2026-11-29-readiness-decisions.md` in F-1) | Match (except F-1) |
