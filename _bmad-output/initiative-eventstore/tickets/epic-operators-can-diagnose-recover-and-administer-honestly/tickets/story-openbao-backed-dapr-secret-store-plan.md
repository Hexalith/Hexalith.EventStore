---
title: 'OpenBao-Backed DAPR Secret Store'
type: feature
ticket: '6'
created: '2026-12-19'
status: done
baseline_revision: '8a6abcbe5c71705fcf1d33b445688bed970c18f1'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran:
  - quick
review_loop_iteration: 0
context:
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/archive-v6/epics.md
  - docs/architecture/dapr-infrastructure-inventory.yaml
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R3, R7, R16, R17

**Problem:** Production `deploy/dapr/` manifests still use `{env:...}` credential placeholders with no canonical `openbao` DAPR component, value-free secret contract, per-app OpenBao policies, or default-deny DAPR secret scopes; application secret retrieval lacks bounded in-memory caching, readiness gating, buffer zeroization across OIDC/digest consumers, and Aspire local OpenBao composition with real OpenBao-through-DAPR proof.

**Approach:** Establish the canonical value-free `deploy/dapr/openbao-secret-contract.yaml`, singleton `openbao` (`secretstores.hashicorp.vault/v1`) component template, per-app OpenBao policies, default-deny DAPR secret scopes, and `secretKeyRef` production component bindings; build a reusable EventStore-owned DAPR secret provider (exact-map/generation validation, bounded `maxAge` < overlap caching, zeroization, readiness check, rotation acknowledgement) wired into EventStore, Admin.UI, and workload OIDC consumers; compose a pinned local OpenBao container in Aspire; align deployment/security/ACA docs; and verify with contract/YAML/secret-scan/unit tests plus a real pinned OpenBao live-sidecar test accessed solely via DAPR.

## Boundaries & Constraints

**Always:**
- R3 / R17 (AD-24): Singleton DAPR component named `openbao` (`secretstores.hashicorp.vault`, `v1`, `vaultValueType: map`, `vaultKVUsePrefix: true`); non-dev uses HTTPS + cert verification (`skipVerify: "false"`), prefers `vaultTokenMountPath`, and keeps bootstrap token, `DAPR_API_TOKEN`, `APP_API_TOKEN`, and TLS trust uncommitted and outside the DAPR/OpenBao lookup cycle.
- R3 / R17: Both `openbao` and automatic `kubernetes` DAPR secret stores enforce `defaultAccess: deny` with exact-key `allowedSecrets`; Kubernetes Secrets are restricted to the documented bootstrap exception (exact credential, consumer, reason, custody/rotation, removal trigger) plus the separately approved FR37 `crypto.dapr.kubernetes.secrets/v1` KEK profile.
- R3 / R17: Asymmetric AD-28/AD-24 issuer apps hold least-privilege access only to their own signing private key while receivers hold verification-only public material; AD-36 OIDC workload client and bootstrap credentials are scoped strictly per consuming app ID; retired Story 4.16 in-`daprd` HMAC erasure verifier has zero key distribution entries.
- R7 (NFR4): Zero committed secrets, inline `vaultToken`, plaintext credentials, or logged secret values; local dev/test tokens use Aspire secret parameters, protected temporary token files, or runtime-generated fixtures and are labeled non-production.
- R3 / R17 (Decision — OpenBao Security Floor): Raise the OpenBao floor comparator in `ProductionProfileValidator.cs`, `tools/dapr_phase_b_rehearsal.py`, and `deploy/dapr/openbao-secret-contract.yaml` to the advisory-patched floor (`>= 2.7.2` or `2.6.x >= 2.6.5`), and pin local Aspire dev and live-sidecar tests to the multi-arch `quay.io/openbao/openbao:2.7.3` OCI digest (still labeled non-production in dev mode).
- R16 / R17: Application code retrieves runtime secrets solely via injected `DaprClient.GetSecretAsync("openbao", logicalName, ...)`, validates exact map keys/shapes and non-secret `generation`, caches in memory only for `maxAge` < rotation overlap, zeroes/discards replaced sensitive buffers, fails closed on refresh/expiry/mismatch (marking readiness false until bounded recheck), and propagates cancellation.

**Never:**
- Never import OpenBao/Vault SDKs in application code, call OpenBao HTTP APIs directly from apps, use `BulkGetSecret`, pin serving-path `metadata.version_id`, persist secrets to disk, merge generations, or fall back to plaintext/alternate providers in non-Development.
- Never claim automatic Vault-token reload unsupported by `secretstores.hashicorp.vault/v1` (bootstrap token rotation requires controlled sidecar rollout/restart) or treat ACA managed DAPR / Azure Key Vault guidance as satisfying AD-24.
- Never edit `references/Hexalith.Builds/**` or `.github/**` (CiCd-owned), add new `.csproj` files (74-project closed universe in `DaprInfrastructureBoundaryTests`), weaken `ProductionProfileValidator`/`SecretsProtectionTests`, or expose `openbao` to zero-infra sidecars that do not require it.
- Never absorb sibling/later stories: Story 5.7 (asymmetric actor execution-context wire protocol migration & operational/tenants state-store split), Story 7.7 (topology-wide health matrix), Story 7.8 (full resiliency target expansion), Story 7.9 (repo-wide image digest enforcement), Story 7.10 (CI lane recovery), or Epic 8 (FR37 payload KEK custody).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R17 | Valid contract & manifest validation | `openbao-secret-contract.yaml`, `secretstore-openbao.yaml`, `accesscontrol*.yaml`, `openbao/policies/*.hcl`, prod components | Single `openbao` component, exact `secretKeyRef` + `auth.secretStore: openbao`, default-deny scopes (`openbao` + `kubernetes`), matching per-app policies, no values | Validation fails on duplicate names, extra/missing consumers, shape/policy/scope drift, `{env:...}` secret placeholders, inline `vaultToken`, `skipVerify: true`, or secret-like literals |
| R17 | Runtime secret lookup & bounded cache | `GetSecretAsync("openbao", logicalName)` returns valid map with expected `generation` | Validates exact keys/shapes, caches in memory for `maxAge` < overlap, records generation ack, readiness healthy | Missing/extra keys, wrong shape, missing/mismatched `generation`, or store error throws value-free exception, disables dependent op, marks readiness unhealthy |
| R17 | Cache expiry & failed refresh | Cached secret passes `maxAge`; next refresh fails or returns denied/malformed data | Expired secret is never used; replaced buffers zeroed; readiness turns false until bounded recheck succeeds | Never returns stale/expired value; never merges keys across generations; propagates `OperationCanceledException` |
| R17 | Planned rotation (publish → overlap → ack → revoke) | OpenBao publishes `gen+1` map; consumer refreshes | Consumer atomically swaps to `gen+1`, zeroes prior buffers, reports acknowledged `generation` while ready | Failed pre-ack refresh retains rollback path via restored generation; never infers ack from elapsed time alone |
| R16 | Real pinned OpenBao via DAPR | Seeded OpenBao KV v2 (`vaultKVPrefix: dapr`, `vaultValueType: map`) + live `daprd` sidecar with `defaultAccess: deny` | Allowed app retrieves map & initializes dependent component; rotation advances generation; denied app rejected | Denied app receives failure learning neither value nor key existence; all logs/diagnostics/evidence are value-free |

</frozen-after-approval>

## Code Map

- `deploy/dapr/` -- Production DAPR manifests (`statestore-{postgresql,cosmosdb}.yaml`, `pubsub-{kafka,rabbitmq,servicebus}.yaml`, `accesscontrol*.yaml`, `resiliency.yaml`); add `openbao-secret-contract.yaml`, `secretstore-openbao.yaml`, and `openbao/policies/*.hcl`.
- `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs` & `tools/dapr_phase_b_rehearsal.py` -- Existing `openbao` (`secretstores.hashicorp.vault`) and OpenBao version floor checks (`L138-174`, `L290-310`, `L501`; Python `L463`, `L833`); raise floor to `>= 2.7.2 || 2.6.x >= 2.6.5` and update `ProductionProfileTests.cs`, synthetic profile fixtures, `tools/tests/test_dapr_phase_b_rehearsal.py`, and `docs/architecture/production-profile-v1.md`.
- `src/Hexalith.EventStore.Contracts/` & `src/Hexalith.EventStore.Client/` -- `Client` already references `Dapr.Client` and is referenced by `Server`, `Admin.UI`, and `DomainService`; host shared provider-neutral secret contract interfaces/options in `Contracts` and `DaprOpenBaoSecretProvider` (bounded cache, generation validation, zeroization, rotation ack, readiness state) in `Client` to avoid new `.csproj` or `Dapr.Client` references.
- `src/Hexalith.EventStore.Server/Commands/DaprSecretIdempotencyDigestKeyProvider.cs` & `Configuration/IdempotencyAdmissionOptions.cs` -- Existing sole `DaprClient.GetSecretAsync` caller; upgrade to use shared `DaprOpenBaoSecretProvider` with `maxAge`, readiness state, and atomic generation swap.
- `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.cs` & `src/Hexalith.EventStore.Admin.UI/Services/AdminApiAccessTokenProvider.cs` -- Wire optional/production DAPR secret-provider lookup for AD-36 OIDC workload & Admin.UI client credentials while preserving Development config/Aspire channels.
- `src/Hexalith.EventStore/HealthChecks/HealthCheckBuilderExtensions.cs` -- Register `"dapr-secretstore"` (`Unhealthy`, `tags: ["ready"]`, 3s timeout) validating declared runtime secret readiness without disclosing values; update `HealthCheckRegistrationTests.cs`.
- `src/Hexalith.EventStore.Aspire/` & `src/Hexalith.EventStore.AppHost/` -- Add `AddHexalithEventStoreOpenBao` (mirroring `HexalithEventStoreSecurityExtensions.cs` with `EnableOpenBao=false` opt-out, pinned image, Aspire secret param / protected temp token file, health check, `WaitFor`, scoped `openbao` DAPR component via `DaprResourceDirectory`).
- `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` (`DeployTemplateVariantProjector.cs`, `ApprovedTopologyExceptionCatalog.cs`) -- Retire/update replaced secret-placeholder `DEP-*` exceptions cleanly while preserving unrelated Story 5.7 exceptions.
- `tests/Hexalith.EventStore.Server.Tests/` (`DaprComponents/`, `Security/SecretsProtectionTests*.cs`, `Commands/`, `HealthChecks/`) -- Contract/YAML/policy/scope validator tests, tracked-secret OpenBao token (`hvs.*`) scan tests, secret-provider cache/expiry/rotation/negative unit tests.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/` -- Real pinned OpenBao container + real `daprd` sidecar integration test (allowed lookup, dependent component init, rotation, denied app, value-free evidence).
- `docs/guides/{security-model,deployment-kubernetes,dapr-component-reference,deployment-progression,deployment-azure-container-apps,configuration-reference,troubleshooting}.md`, `deploy/README.md`, `samples/deploy/kubernetes/{secrets-template.yaml,README.md}`, `docs/architecture/dapr-infrastructure-inventory.yaml`, `docs/concepts/dapr-infrastructure-boundary.md` -- Align production OpenBao, K8s bootstrap-only exception, and ACA nonconformance guidance while keeping `DaprInfrastructureBoundaryTests` green.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/dapr/openbao-secret-contract.yaml`, `deploy/dapr/secretstore-openbao.yaml`, `deploy/dapr/openbao/policies/*.hcl` -- Author value-free production secret inventory (AD-28/AD-24 asymmetric keypairs, AD-36 OIDC workload/bootstrap creds, operational state/pubsub secrets, `DAPR_API_TOKEN`/`APP_API_TOKEN` startup-only entries, zero 4.16 HMAC entries), singleton `openbao` component, and least-privilege per-app HCL policies -- satisfies R3, R17.
- [x] `deploy/dapr/{statestore,pubsub}-*.yaml`, `deploy/dapr/accesscontrol*.yaml` -- Migrate production component credentials to `secretKeyRef` + `auth.secretStore: openbao`, add `spec.secrets.scopes` (`defaultAccess: deny` for `openbao` and `kubernetes`) with exact `allowedSecrets` -- satisfies R3, R17.
- [x] `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs`, `tools/dapr_phase_b_rehearsal.py`, `docs/architecture/production-profile-v1.md` -- Raise OpenBao floor comparator to `>= 2.7.2` or `2.6.x >= 2.6.5` and update `ProductionProfileTests.cs`, synthetic profile fixtures, and `tools/tests/test_dapr_phase_b_rehearsal.py` -- satisfies R3, R17.
- [x] `src/Hexalith.EventStore.Contracts/Secrets/` & `src/Hexalith.EventStore.Client/Secrets/` -- Implement `OpenBaoSecretContractValidator`, `IDaprSecretProvider` / `DaprOpenBaoSecretProvider` (exact-map validation, non-secret `generation`, `TimeProvider`-backed `maxAge < overlap` cache, buffer zeroization, fail-closed refresh, cancellation, rotation ack state, value-free errors) -- satisfies R7, R17.
- [x] `src/Hexalith.EventStore.Server/Commands/DaprSecretIdempotencyDigestKeyProvider.cs`, `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.cs`, `src/Hexalith.EventStore.Admin.UI/Services/AdminApiAccessTokenProvider.cs`, `src/Hexalith.EventStore/HealthChecks/DaprSecretStoreHealthCheck.cs` -- Wire runtime consumers to the EventStore-owned DAPR secret provider and register `"dapr-secretstore"` readiness check -- satisfies R3, R7, R17.
- [x] `src/Hexalith.EventStore.Aspire/HexalithEventStoreOpenBaoExtensions.cs`, `src/Hexalith.EventStore.AppHost/{Program.cs,DaprComponents/secretstore-openbao.yaml}` -- Provision pinned dev OpenBao container, secret parameter / protected temp token file, health check, `WaitFor`, and scoped `openbao` component labeled non-production -- satisfies R7, R17.
- [x] `tests/Hexalith.EventStore.{Server,AppHost,Contracts,Admin.UI}.Tests/` -- Add structured contract/component/scope/policy/YAML tests, I/O matrix unit tests (cache/expiry/rotation/zeroization/readiness/negative cases), tracked-secret OpenBao token scans, AppHost graph tests, and align `ApprovedTopologyExceptionCatalog` + `HealthCheckRegistrationTests` -- satisfies R7, R16, R17.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Secrets/OpenBaoDaprSecretStoreLiveTests.cs` -- Run real pinned OpenBao container accessed exclusively via live `daprd` proving allowed retrieval, dependent component init, rotation generation update, default-deny cross-app rejection, and value-free output -- satisfies R16, R17.
- [x] `docs/guides/*.md`, `deploy/README.md`, `samples/deploy/kubernetes/*`, `docs/architecture/dapr-infrastructure-inventory.yaml`, `docs/concepts/dapr-infrastructure-boundary.md` -- Update production OpenBao, K8s bootstrap exception, bootstrap token rollout rotation, and ACA nonconformance docs; keep `DaprInfrastructureBoundaryTests` and `validate-docs.sh` green -- satisfies R3, R7, R17.

**Acceptance Criteria:**
- R3, R17: WHEN `deploy/dapr/openbao-secret-contract.yaml`, `secretstore-openbao.yaml`, `accesscontrol*.yaml`, `openbao/policies/*.hcl`, and production component YAMLs are validated, the system shall enforce one singleton `openbao` component (`secretstores.hashicorp.vault/v1`, `vaultValueType: map`, `vaultKVUsePrefix: true`), non-dev HTTPS + cert verification + `vaultTokenMountPath`, exact `secretKeyRef`/`auth.secretStore: openbao` bindings, default-deny `openbao` and `kubernetes` secret scopes, least-privilege asymmetric issuer/verifier and per-app OIDC grants, zero Story 4.16 HMAC entries, and zero secret-like values.
- R7, R17: WHEN an application retrieves or refreshes a runtime secret, the system shall call only `DaprClient.GetSecretAsync("openbao", logicalName, ...)`, validate exact keys/shapes/generation, cache only for `maxAge` < rotation overlap, zero replaced buffers, mark readiness unhealthy on failure/expiry, and report acknowledged generation on rotation without disclosing values or importing Vault/OpenBao SDKs.
- R7, R17: WHEN local Aspire AppHost starts (unless `EnableOpenBao=false`), the system shall provision the pinned non-production OpenBao container with Aspire secret/temp-token bootstrap, health-check and `WaitFor` it before dependent sidecars, and scope `openbao` only to requiring consumers without writing tokens to tracked files or logs.
- R16, R17: WHEN the real-provider live-sidecar test runs against a pinned OpenBao container through `daprd`, allowed consumers retrieve seeded secrets and complete rotation, dependent components initialize, denied consumers learn neither value nor existence, and all evidence is value-free.
- R3, R17: WHEN documentation validation runs, Kubernetes, progression, security, troubleshooting, deploy README, and ACA guidance consistently require OpenBao/DAPR, bound K8s Secrets to the documented bootstrap exception, document controlled sidecar rollout for bootstrap token rotation, and mark ACA managed DAPR / Key Vault nonconforming for AD-24.

## Implementation Notes

- Initial batch of Story 7.6 production manifests, contracts, secret provider, consumer wiring, Aspire composition, and golden fixtures was committed in `36e919eae` through `5e34ae349`; review pass (`quick` lens) verified and patched 8 findings (missing `eventstore-admin-ui` and `tenants` `accesscontrol*.yaml` secret scopes + `ValidateSecretScopes` enforcement, `DomainService` `AddEventStoreDaprSecrets()` + `dapr-secretstore` readiness health checks in `DomainService` and `Admin.UI`, `SecretBuffer`/`DaprOpenBaoSecretProvider` concurrency race and descriptor-fingerprint/`StoreName` enforcement, partial DAPR coordinate & dual-secret fail-closed validation, AppHost `using` cleanup, `SecretsProtectionTests` `allowedSecrets` regex tightening, and deployment/reference doc alignment).
- Local Aspire OpenBao container uses resource name `openbao-server` (keeping DAPR component name `openbao`) pinned to `quay.io/openbao/openbao:2.7.3@sha256:ba4b133eb9586630024e71a617e66f37f29cc3534cdd46a6233e098ceded8dc9`.
- Verification (post-review patches, Release `-p:UseHexalithProjectReferences=false`):
  - `dotnet build Hexalith.EventStore.slnx --configuration Release -p:UseHexalithProjectReferences=false -nodeReuse:false` — 0 warnings, 0 errors.
  - `dotnet test --project tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release --no-build --no-restore -p:UseHexalithProjectReferences=false` — 1890 passed, 0 failed, 2 skipped (env-gated package contract tests).
  - `dotnet test --project tests/Hexalith.EventStore.Admin.UI.Tests/Hexalith.EventStore.Admin.UI.Tests.csproj --configuration Release --no-build --no-restore -p:UseHexalithProjectReferences=false` — 1163 passed, 0 failed, 0 skipped.
  - `dotnet test --project tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj --configuration Release --no-build --no-restore -p:UseHexalithProjectReferences=false` — 2064 passed, 0 failed, 9 skipped.
  - `dotnet test --project tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj --configuration Release --no-build --no-restore -p:UseHexalithProjectReferences=false` — 757 passed, 0 failed, 0 skipped.
  - `dotnet test --project tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Release --no-build --no-restore -p:UseHexalithProjectReferences=false` — 10123 passed, 0 failed, 26 skipped.
  - `dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Secrets.OpenBaoDaprSecretStoreLiveTests` — 1 passed, 0 failed (real pinned OpenBao 2.7.3 + `daprd` 1.19.3).
  - `python3 -m unittest tools/tests/test_dapr_phase_b_rehearsal.py` — 10 passed, 0 failed.
  - `npx markdownlint-cli2` on all 11 touched docs (0 issues) + `bash scripts/check-doc-versions.sh` (passed; full `validate-docs.sh` fails only on pre-existing untouched docs and lychee v0.24.2 `lychee.toml` key mismatch).

## Plan Change Log

## Review Triage Log

| # | Lens | Finding | Verdict | Route | Evidence |
|---|------|---------|---------|-------|----------|
| 1 | `quick` | Missing DAPR secret-scope `Configuration` manifests for `eventstore-admin-ui` & `tenants` and incomplete `ValidateSecretScopes` enforcement | `high` | `patch` | Verified: `deploy/dapr/` lacked `accesscontrol.eventstore-admin-ui.yaml` and `accesscontrol.tenants.yaml`; `ValidateSecretScopes` iterated `secretScopes.GroupBy(AppId)` without checking all `contractConsumers` or duplicate store scopes. |
| 2 | `quick` | `IApplicationSecretProvider` not registered in `DomainService` (breaking OpenBao OIDC workload credential retrieval for `sample`/`tenants`) | `high` | `patch` | Verified: `EventStoreDomainServiceExtensions` registers `DaprClient` and `AddEventStoreWorkloadAssertionIssuer()` but omitted `AddEventStoreDaprSecrets()`, causing runtime `"secret-provider-unavailable"` failures. (`Admin.Server.Host` has no OIDC workload secret in `openbao-secret-contract.yaml`.) |
| 3 | `quick` | `Admin.UI` and `DomainService` register no `dapr-secretstore` readiness health check | `high` | `patch` | Verified: `"dapr-secretstore"` (`Unhealthy`, `tags: ["ready"]`) was registered only in `Hexalith.EventStore`; `Admin.UI` and `DomainService` hosts consuming OpenBao runtime secrets lacked readiness gating. |
| 4 | `quick` | Concurrent in-place `ZeroMemory` and double-read data race in `SecretBuffer` and `DaprOpenBaoSecretProvider` | `high` | `patch` | Verified: `SecretBuffer.Clone()` read `_bytes` twice unsynchronized while `Dispose()` zeroed in place; `DaprOpenBaoSecretProvider` fast-path read and eviction/disposal raced outside synchronization. |
| 5 | `quick` | `DaprOpenBaoSecretProvider` cache keyed only by `LogicalName` ignores descriptor changes; `Options.StoreName` unused | `medium` | `patch` | Verified: `TryGetValidCachedClone` and `ValidateReadinessAsync` ignored changes to `ExpectedKeys`, `AllowExactDeclaredKeysOnly`, or shorter `CacheMaxAge`; `DaprOpenBaoSecretProviderOptions.StoreName` was never checked. |
| 6 | `quick` | Partial DAPR secret coordinates bypass `ValidateWorkloadAssertionIssuerOptions`; `AdminApiAccessTokenProvider` silently ignores dual inline `ClientSecret` or non-`client_credentials` grant | `medium` | `patch` | Verified: `ValidateWorkloadAssertionIssuerOptions` gated checks on `HasDaprSecretCredentials()`, skipping partial coordinates; `AdminApiAccessTokenProvider` did not fail closed on inline `ClientSecret` or mismatched grant when DAPR coordinates were set. |
| 7 | `quick` | `DaprSecretIdempotencyDigestKeyProvider` sets `AllowExactDeclaredKeysOnly: false` | `false` | rejected | Refuted: intentional to preserve pre-existing staged key-ring rotation contract (`IdempotencyDigestKeyRingTests.DaprSecretProvider_ValidGeneration_ResolvesOnlyActiveAndReaders`, commit `8fe161c08`) where maps retain a `"retired"` key during overlap; `DaprOpenBaoSecretProvider` defaults to `AllowExactDeclaredKeysOnly: true` for OIDC/general maps. |
| 8 | `quick` | Local AppHost leaks temp OpenBao dev root token file if startup or `RunAsync` throws | `medium` | `patch` | Verified: `src/Hexalith.EventStore.AppHost/Program.cs` called `openBao?.Dispose()` and `daprResources.Dispose()` only after `RunAsync()` without `using` declarations. |
| 9 | `quick` | Deployment and reference guides retain contradictory `secretstores.kubernetes` / `{env:...}` credential guidance | `high` | `patch` | Verified: `docs/guides/deployment-kubernetes.md` (L479–580, 711, 1042), `deploy/README.md` (L60–116, 188–193), `docs/guides/dapr-component-reference.md` (L186, 356, 506–515, 665, 691), and `docs/guides/security-model.md` (L532–534) retained legacy K8s Secrets / `{env:...}` credential examples contradicting AD-24. |

## Design Notes

- **Shared DAPR secret boundary without new projects:** `Hexalith.EventStore.Contracts` holds provider-neutral abstractions (`IApplicationSecretProvider`, `SecretMapDescriptor`, `SecretRetrievalResult`, `SecretContractValidationResult`) and YAML/contract validation helpers; `Hexalith.EventStore.Client` (already referencing `Dapr.Client`) holds `DaprOpenBaoSecretProvider` (single-flight `SemaphoreSlim`, `TimeProvider`-based `maxAge` TTL < overlap, atomic generation swap, `CryptographicOperations.ZeroMemory` on replaced `byte[]` buffers, last-known readiness & acknowledged-generation status). This lets `Server`, `Admin.UI`, `ServiceDefaults` (via interface), and `DomainService` share one fail-closed implementation without adding `.csproj` files or `Dapr.Client` package references.
- **No bootstrap cycle:** `DAPR_API_TOKEN`, `APP_API_TOKEN`, OpenBao `vaultTokenMountPath`, and TLS trust bundles are inventoried as `startup-only` platform/bootstrap inputs outside the DAPR/OpenBao lookup cycle; rotating the OpenBao bootstrap token requires a controlled sidecar rollout/restart with readiness false until re-validated.
- **Topology drift hygiene:** Updating `deploy/dapr/{statestore,pubsub}-*.yaml` from `{env:...}` to `secretKeyRef` + `auth.secretStore: openbao` resolves the pre-5.7 secret-placeholder exceptions in `ApprovedTopologyExceptionCatalog.cs` while keeping unrelated Story 5.7 exceptions (state-store split, ACL expansion) untouched.

## Verification

**Commands:**
- `python3 -m unittest tools/tests/test_dapr_phase_b_rehearsal.py` -- expected: all rehearsal validator tests pass with updated `>= 2.7.2` / `>= 2.6.5` floor
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/` -- expected: all tests pass including `ProductionProfile*`, `OpenBaoSecretContract*`, and `DaprInfrastructureBoundaryTests`
- `dotnet test tests/Hexalith.EventStore.Server.Tests/` -- expected: all DAPR component/contract/scope/policy/secret-scan/provider/health-check tests pass
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/` -- expected: AppHost OpenBao graph tests and `DeterministicTopologyDriftTests` pass
- `dotnet test tests/Hexalith.EventStore.Admin.UI.Tests/` -- expected: Admin.UI OpenBao secret retrieval and existing UI tests pass
- `dotnet test tests/Hexalith.EventStore.Server.LiveSidecar.Tests/` (focused OpenBao live test) -- expected: real pinned OpenBao through live `daprd` passes with value-free output
- `bash scripts/validate-docs.sh` -- expected: markdownlint, lychee links, and doc checks pass
- `dotnet build Hexalith.EventStore.slnx --configuration Release -p:UseHexalithProjectReferences=false` -- expected: 0 warnings, 0 errors
- `python3 references/Hexalith.Builds/check.py` -- expected: passes before any push

**CI & PR Verification Record:**
- **PR:** https://github.com/Hexalith/Hexalith.EventStore/pull/462 (`MERGED` into `main` on `2026-12-19T17:39:56Z`)
- **Merge Commit SHA:** `f66cc2a91b52e600ba5f578be4f5fc3970dad6f7` (verified PR head SHA `e59860621719a22be0f62ed38b5336bd0c6afd54`)
- **GitHub Actions CI:** `ci / Build and tests` — `SUCCESS` (31m42s) — https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50511646299/job/155857042865
- **Local Pre-Push Gate:** `python3 references/Hexalith.Builds/check.py` — exit 0 on `e59860621719a22be0f62ed38b5336bd0c6afd54`
