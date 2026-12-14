---
title: Admin Claims Normalization
type: feature
ticket: 2
created: '2026-12-06'
status: done
baseline_revision: '71812b988c76e87d673763e19cdd4771476ed0ec'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R3 (Admin claims), R5 (fail-closed security), R6 (explicit tenant isolation).

**Problem:** Gateway and Admin disagree on how claim inputs become authority. Existing canonical or role claims can skip validation, and controller-local scope defaults can make an omitted tenant authorize work.

**Approach:** Implement one human claims contract for both hosts and derive Admin policy authority only from its validated result. Require explicit scope before protected Admin work.

## Boundaries & Constraints

**Always:** Use AD-10 bearer validation and the AD-27 tenant grammar. Preserve authenticated source identity and leave unauthenticated identities unchanged and inert. Do not combine privileges from distinct authenticated identities. Preserve cataloged explicit platform admission as a separate scope.

**Never:** Infer a tenant or global scope from omission, trust an incoming Admin role or caller flag, or weaken signed-direct grant rules. No UI redesign, interactive OIDC (7.16), mutation audit expansion (7.3), deferred operation implementation, or workload authentication redesign.

**Approved role and wire contract:** Global Admin requires exactly one native JSON boolean `global_admin: true` in the successfully validated human bearer token, in every environment. No string fallback. Update the checked-in local Keycloak mapper to emit the same JSON type. Otherwise the highest supported role is Operator for exact `command:replay` with valid tenant grants, then ReadOnly for exact `admin:read` with valid tenant grants. A tenant grant alone gives no Admin role. A tenant-scoped action requires an explicit canonical tenant even for global Admin. Existing cataloged platform reads keep their separate explicit scope and permission checks without inferring a tenant role.

## I/O & Edge-Case Matrix

| ID | Input | Expected behavior |
|---|---|---|
| R3 | JSON string array, ASCII-space list, repeated raw claims, singular aliases, existing canonical claims, and `sub` | Both hosts produce the same bounded normalized tenant/domain/permission and name-identifier values, once per canonical value. |
| R3/R5 | Malformed JSON, non-string/null items, blank/control/non-ASCII values, reserved delimiters, and length/count overflow | Reject malformed authority without permissive fallback or disclosure. Do not turn a rejected restriction into an absent restriction. |
| R3/R5 | Repeated transformations, prepopulated derived roles, and multiple identities | Stable output, no duplicate or contradictory authority, no validation bypass, and no authority contributed by unauthenticated identities. |
| R5 | Unknown permission, case or Unicode lookalike, role alias, admin flag, and malformed global claim | No privilege elevation or mutation admission. Only a trusted, authenticated global input can grant the global role. |
| R5/R6 | Same-tenant, cross-tenant, missing, duplicate, malformed and multi-grant requests under read, operator and global policies | Only authorized explicit tenant or cataloged platform scope reaches services. Denial discloses no existence or grant details and performs zero protected work. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.cs` is the shared AD-10 validation owner. Use a shared normalization result thereabouts, composed via the two hosts’ `Authentication/ConfigureJwtBearerOptions.cs`, without enrolling workloads or forwarded-owner JWTs in global authority.
- `src/Hexalith.EventStore/Authentication/EventStoreClaimsTransformation.cs` is compiled into Gateway. `Authorization/GlobalAdministratorHelper.cs`, `ClaimsRbacValidator.cs` and `Authentication/ForwardedOwnerQueryCaller.cs` are rollout constraints. The latter requires explicit signed tenant grants, and fallback RBAC treats absent restrictions differently from invalid restrictions.
- `src/Hexalith.EventStore.Contracts/Identity/TenantCanonicalizer.cs` owns canonical tenant and grant validation. `Routing/AdminPlatformScopeCatalog.cs` declares platform reads and their exact `admin:read` permission.
- `src/Hexalith.EventStore.Admin.Server/Authorization/` owns projection, tenant filtering and bounded denial. `Configuration/ServiceCollectionExtensions.cs` installs policies. `Controllers/Admin{Backups,Consistency,DeadLetters,Dapr,Projections,Storage,Tenants}Controller.cs` are the scope/bypass inventory. Host `Middleware/CorrelationIdMiddleware.cs` currently uses GUIDs.

## Tasks & Acceptance

- [x] `src/Hexalith.EventStore.ServiceDefaults/Authentication/` and both host `ConfigureJwtBearerOptions.cs` files — normalize bounded, exact-name input per authenticated identity and record trusted human-bearer provenance at successful token validation. Check original signed JSON kind and cardinality, not flattened role claims. Keep server-owned authority non-spoofable.
- [x] `src/Hexalith.EventStore.AppHost/KeycloakRealms/hexalith-realm.json` — emit native boolean global claims from both local mapper registrations and keep the sample read-only account appropriately permissioned where the Admin path relies on it. Do not retain the reserved `system` as a public issuer tenant grant.
- [x] Gateway transformer, global helper, RBAC and forwarded-owner boundary — adapt to the result without letting a claim alias masquerade as an explicitly signed `eventstore:tenant` or relaxing existing owner-query duplicate rejection. Preserve the difference between absent and invalid restrictions.
- [x] Admin server policies, filter, controller scope gates and host correlation middleware — project one derived role and authorize from the result. Canonicalize requested tenant before any call, eliminate fallbacks, preserve explicit platform admission, and share bounded denial with safe correlation and challenge headers.
- [x] `tests/Hexalith.EventStore.Server.Tests/Authentication/`, `tests/Hexalith.EventStore.Admin.Server.Tests/Authorization/`, `IntegrationTests/AdminAuthorizationIntegrationTests.cs` within that project, and `tests/Hexalith.EventStore.Admin.Server.Host.Tests/HostBootstrapTests.cs` — run common shape/boundary/parity fixtures twice and extend real bearer and MVC lanes. Spy on read, mutation and audit/state seams and assert exact scope and zero denied work. Cover both accepted and rejected production issuer, audience, signing key, algorithm and schema cases with runtime credentials.
- [x] `docs/guides/security-model.md`, `docs/guides/troubleshooting.md`, and `docs/brownfield/api-contracts.md` — replace stale claim-skipping, fallback and omitted-scope descriptions with the canonical mapping where applicable.

**Acceptance Criteria:**

- R3: WHEN the identical authenticated fixture passes through Gateway and Admin twice, the observable canonical claims shall be identical across both passes and hosts.
- R5: WHEN a representative read, operator mutation or Admin-only action is denied, the configured service/lookup/mutation/audit probes shall record zero calls and the response shall remain bounded, redacted and correlation-safe.
- R6: WHEN an authorized explicit mixed-case tenant reaches a scope-bearing action, the service shall see exactly the matching canonical tenant. A cataloged platform action shall use its explicit namespace without a synthetic tenant.

## Implementation Notes

- Both human JWT events call the shared authority reader. Existing workload/channel identities are not reprojected, and forwarded-owner JWT processing retains signed direct tenant grant provenance without granting human Admin.
- Admin policies inspect the typed normalized role requirement. Route/query/body scope checks run before tenant-scoped MVC actions and preserve the existing explicit platform catalog and tenantless Admin-only endpoints. The 68-action metadata check verifies the effective filters against API documentation.
- Matrix evidence is exercised by shared `HumanClaimsFixtures` in both transformation suites, real signed `HumanBearerAuthenticationTests` and `HostBootstrapTests`, and Admin MVC tests for missing, ambiguous, malformed, cross-tenant, same-tenant and global cases with service-call assertions.
- The review patch carries the same normalized role and scope through the Gateway command-activity read and Operations human dead-letter relay. It also rejects case-lookalike canonical restrictions and uses the verified subject for retained backup admission attribution.

## Plan Change Log

## Review Triage Log

Quick review pass 1 — 3 high, 6 medium, no low, false, or unresolved findings.

| Finding | Verdict | Route | Evidence and action |
|---|---|---|---|
| Unscoped Dapr diagnostics | medium | defer | Dapr component/status/history routes have fixed tenantless operations and their existing ReadOnly policy. No caller-supplied tenant is used to scope them. Preserve their existing contract and classify explicit infrastructure scope separately. |
| Case-variant canonical restriction | high | patch | The normalizer dropped the claim while fallback RBAC interpreted no permission or domain restriction as unrestricted. Reject the invalid canonical name and test it. |
| Gateway snapshot body scope conflict | medium | defer | Direct Gateway mutation body/query ambiguity predates 7.2. The Admin MVC path verifies physical tenant cardinality. A separate Gateway request-boundary patch should prove its input and downstream state behavior together. |
| Gateway command-activity read drift | high | patch | `DaprStreamQueryService` forwards to Gateway's `AdminCommandsQueryController`, whose tenant check alone did not implement AdminReadOnly. Apply the same role and explicit tenant/platform checks before the reader. |
| Operations forwarded identity drift | high | patch | Admin sends the original bearer. The dead-letter receiver's independent raw role parser could deny normalized alias inputs or elevate an untrusted role. Replace it with the same human authority contract, preserving its channel and tenant guards. |
| Tenantless Pub/Sub dead-letter display | medium | defer | The read-only dashboard requests a count with no selected tenant. The new deny is intentional and the existing display falls back to N/A. A UI follow-up can pass a selected tenant or remove the unsupported global metric request. |
| Backup mutation subject attribution | medium | patch | A signed mapped name identifier could satisfy host authentication while the controller only read `sub` and wrote `anonymous`. Read the canonical verified subject and do not enter the command service without it. |
| Opaque cross-tenant read test | medium | patch | The old test reached no lookup after failing the role gate, so it did not prove tenant-scope rejection. Supply the valid ReadOnly permission and keep the zero-lookup assertion. |
| External Admin host setup | medium | patch | The extension's setup omitted shared bearer validation and the normalization callback. Document both prerequisites. Do not automatically elevate arbitrary host JWT configuration. |

## Design Notes

Count entries before deduplication. Reuse 64 entries and 512 characters from Gateway query authority bounds for permission/role values, and 64 characters for tenants/domains from existing identity and request validation. Bound raw input before parsing. Deduplicate harmless repeated alias representations ordinally while retaining AD-27 rejection of ambiguous direct tenant grants and duplicate request fields. Do not grant a role from one identity using another identity’s tenant set.

## Verification

- Run `run-with-temp dotnet test --project tests/<lane>/<lane>.csproj -c Debug -p:UseHexalithProjectReferences=true` for `Hexalith.EventStore.Admin.Server.Tests`, `Hexalith.EventStore.Admin.Server.Host.Tests`, `Hexalith.EventStore.Server.Tests` and `Hexalith.EventStore.ServiceDefaults.Tests` separately. Inspect counts and skips, with individual xUnit class runs for focused triage.
- Run `run-with-temp dotnet build Hexalith.EventStore.slnx -c Release -m:1` and `git diff --check`. Run the Admin endpoint inventory verifier if policy metadata changes. Record exact commands and observed results before requesting review.

**Observed on the Story 7.2 worktree**

- Serialized Release solution build passed with zero warnings and errors. The affected Release test assemblies passed 417 focused Gateway tests and 48 focused Admin tests, with no skips.
- Admin.Server Debug finished with 856 passed and 13 pre-existing skips. Admin Host passed 70/70, ServiceDefaults 160/160, and the focused Keycloak realm configuration tests 5/5.
- `run-with-temp python3 scripts/verify-admin-endpoint-inventory.py` verified all 68 actions. `git diff --check` passed.
- Disposable Keycloak 26.8 smoke imported the checked-in realm with runtime-generated credentials. Its issued token carried native boolean `global_admin: true` and no `system` public tenant grant. The container was removed.
- Full Gateway Debug ran with the official pinned Tenants Contracts package in a disposable `NUGET_PACKAGES` / `NUGET_HTTP_CACHE_PATH` overlay. It finished with 8,981 passed, 25 existing skips and one scanner failure out of 9,007 before the final narrow alias and Unicode changes. The final focused Release runs cover those changes.
- Independently reproduced `Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` with the unchanged scanner against a disposable `git archive` of the baseline revision, using xUnit `-method`. It reports the same three locations in pre-existing Dapr negative fixtures: `DaprInfrastructureBoundaryTests.cs` 697 and 706, and `neg-app-provider-credentials/src/SampleService/appsettings.json` 3. Those fixtures and the gate are unchanged. The broad gate is not green and no completion is claimed.

**Final review-patch verification**

- `run-with-temp dotnet build Hexalith.EventStore.slnx -c Release -m:1` passed with zero warnings and errors.
- `run-with-temp dotnet tests/<lane>/bin/Release/net11.0/<lane>.dll -noLogo` passed the full Admin.Server suite (857 passed, 13 pre-existing skips), Admin Host (70), and ServiceDefaults (160). Direct `-class` runs passed the Gateway normalization, bearer, RBAC, forwarded-owner and Admin scope slices (159) and Operations `HttpHostSecurityTests` (74), with no failures or skips in the focused runs.
- The full Gateway run was not repeated after the review patch because the separate baseline reproduction proved its remaining blocker already exists outside Story 7.2. The exact final-source affected lanes are green, and the story remains in review pending the repository-wide gate.

**Secrets-scan follow-up**

- On `f8c47d8888ca4ee2c48ae2ce5f2f81e0d76cffa6`, `run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -noLogo -method Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` reproduced the recorded failure: 1 failed, 0 skipped, with the same three Dapr fixture locations. The same command after the fixture edits passed: 1 passed, 0 failed, 0 skipped. The scanner reads the current Git-tracked files and was not changed.
- The static negative `appsettings.json` retains its prohibited connection-string key with an inert password placeholder. The nested-object and array cases generate a synthetic password at test runtime and keep the same JSON paths, provider markers and assertions. No Dapr evaluator, production configuration or scan rules changed.
- In a `run-with-temp` checkout of that revision with only the two fixture edits overlaid and root submodules exported at their pinned revisions, `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true` passed with 0 warnings and 0 errors. `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests.dll -noLogo -class Hexalith.EventStore.Contracts.Tests.Packaging.DaprInfrastructureBoundaryTests` returned 38 passed, 1 failed, 0 skipped.
- In the same disposable checkout setup, `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests.dll -noLogo -method Hexalith.EventStore.Contracts.Tests.Packaging.DaprInfrastructureBoundaryTests.AppSettingsScannerCatchesArrayCredentialsUnscopedAllowedKeysAndNestedObjectSecrets -method Hexalith.EventStore.Contracts.Tests.Packaging.DaprInfrastructureBoundaryTests.NegativeFixturesFailWithExpectedActionableReasonCodes` passed all 12 affected cases, with 0 failures and 0 skips.
- The only class failure was `LiveInventoryPassesClosedUniverseBuildsGitlinkActorMatrixAndBoundaryScan`. It also failed independently with `run-with-temp dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Release/net11.0/Hexalith.EventStore.Contracts.Tests.dll -noLogo -method Hexalith.EventStore.Contracts.Tests.Packaging.DaprInfrastructureBoundaryTests.LiveInventoryPassesClosedUniverseBuildsGitlinkActorMatrixAndBoundaryScan`. The unchanged inventory binds Builds `e4c75d97deb0a22ea277dcffe4712f65ba62aad0` and Dapr `1.19.2`, while HEAD pins Builds `2a7c80630e4fe2a13b322fd4c1d9410adf64fa9a` with Dapr `1.19.3`. This is a separate blocker outside the fixture correction.
- Quick review found no issues in the fixture diff. `git diff --check` passed. The local scan blocker is cleared. This local verification is separate from PR check evidence. Story 7.2 remains `in-review` pending required green PR checks on the exact commit and maintainer approval.

**Hosted CI & acceptance (2026-12-14):**

- Squash-merged to `main` via [PR #431](https://github.com/Hexalith/Hexalith.EventStore/pull/431) (`4aa0de0153824f1e9a34d02889c8bb2c17170609`, 2026-12-06). Its `ci / build-and-test` and `ci / contracts` failures were caused by pre-existing `main` regressions resolved the next day in [PR #434](https://github.com/Hexalith/Hexalith.EventStore/pull/434) (`bb300db28`, 19/19 active checks green: [CI run 47914185684](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914185684), [Integration Tests run 47914184257](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914184257)), and `main` remained green at `d05f325e6` ([CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669)).
- Owner accepted PR `#434` / `d05f325e6` as superseding green hosted CI and closed Story 7.2 to `done` on 2026-12-14 (aligned `risk: high` in Epic 7's breakdown).
