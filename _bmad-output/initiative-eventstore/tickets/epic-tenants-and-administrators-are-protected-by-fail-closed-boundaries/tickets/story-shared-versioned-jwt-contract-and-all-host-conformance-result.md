---
title: "Shared Versioned JWT Contract And All-Host Conformance"
ticket: 11
status: blocked
interactive: false
review: medium
review_model: "session model"
baseline_revision: "9cb3ce35058d1a61d85612210992676c8a71bd04"
blocked_at: "2026-12-25"
blocked_reason: "ServiceDefaults 7.6.0 now builds with Tenants but lacks JWT v1 inventory and workload rejection. G-AUTH-HOSTS still requires a qualified release pair, independent deployment fingerprints, and exact-commit CI and PR evidence."
---

## Outcome

The maintainer authorized uncommitted changes on both main branches. EventStore started at `9cb3ce35058d1a61d85612210992676c8a71bd04` and Tenants at `1754888afbd18955e43929aa104b068b46a846f4`. No release, dependency, gitlink, workflow, branch or remote changed in either checkout. The 12 approved Story 5.10 files still match their reviewed hashes. The verification copies excluded unrelated work.

**Package compilation fixed. Release remains blocked.** Tenants builds against ServiceDefaults 7.6.0 using the published validation APIs. That SDK has no v1 inventory. The compatibility path refuses inventory pins that it cannot verify. It emits no v1 evidence. New EventStore source uses the native inventory. Release requires a qualified EventStore package carrying the reviewed contract, a matching Tenants revision, independent deployment fingerprints, and CI and PR evidence for the exact revisions.

## Verification & AC Proof

Paths are relative to EventStore unless they begin with `../tenants`. The [local evidence directory](../../../../../artifacts/story-5-11-jwt/) contains the run logs and source manifests. The SHA-256 fingerprint for contract v1 is `3cd84175ff202acf2be451b0f6b6ecd1a6569a3859960b5ad16eb755b5e767ed`.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| R10 | `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.cs:115` | `JwtHostInventoryTests.SymmetricModeRequiresAnExplicitAlgorithm` and `RejectsSymmetricModeBeforeServing` | PASS locally. A missing list failed the new regression test before the fix. HS256 now requires explicit configuration. Release qualification remains open. |
| One versioned JWT contract with a fingerprint | `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.Profiles.cs:14` and `JwtHosts.json:2` | `JwtHostInventoryTests.ContractAndProfilesMatchTheReviewedInventory` | PASS. The version, contract and three profile fingerprints match. |
| Each consumes that contract and reports its fingerprint | `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtHostInventory.cs:30` | Compared startup log fields to `JwtHosts.json` in `applications.log` and `local-evidence.txt` | PASS for 11 local source application hosts and 3 runnable fixture projects under test configuration. BLOCKED on the published pair. ServiceDefaults 7.6.0 cannot report contract v1. |
| Tenants API uses the shared contract in every supported mode | `../tenants/src/Hexalith.Tenants.Api/Program.cs:44` and `Services/ProductionApiAuthentication.cs:13` | `EveryModeRejectsInvalidCredentials`, `SymmetricSigningPostureIsEnforcedBeforeServing` and `UnverifiableInventoryPinsPreventStartup` on all four Tenants hosts | PASS for the tested Development and Staging symmetric and authority modes and Production authority mode. Only the new source reports the v1 fingerprint. |
| Enumerates every externally reachable or JWT-binding host, including hosts added later | `scripts/verify-jwt-hosts.py:33` and `:68` | `run-with-temp python3 -B scripts/tests/test_jwt_hosts.py` | PASS, 8 tests. Scans .NET projects, JWT-binding executables and generated controller fixtures. Detected a generated receiver in `RouteCatalogV3IngressTests` after the scan stopped relying on filenames. Custom indirect bindings outside these discovery patterns remain a risk. |
| Any host that does not consume the contract fails the test | `scripts/verify-jwt-hosts.py:92` and `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtHostInventory.cs:46` | `HostDiscoveryTests`, `StartupRefusesUnknownOrDriftingValidators` and `UnavailableWorkloadCannotReportProductionReadiness` | PASS for the tested omissions, unknown validators, changed options and mismatched pins. The release gate rejects the actual Tenants v8.2.6 pin. |
| Production and break-glass | `tests/Shared/JwtHostStartupConformance.cs:12`, `../tenants/tests/Shared/JwtHostTests.cs:125` | `InvalidSigningPosturesPreventUiStartup`, `InvalidSigningPosturesPreventBothPublicHostsStarting`, `InvalidSigningPosturesPreventOperatorHostStartup`, `GeneratedReceiverRejectsInvalidSigningModeBeforeServing` and Tenants host tests | PASS. Production refused symmetric keys with the flag enabled and disabled. Staging refused a key without the flag. |
| Algorithm, issuer, audience, signature, lifetime, role and tenant | `tests/Shared/JwtHostConformance.cs:18`, `../tenants/tests/Shared/JwtHostTests.cs:38` | `HostAcceptsOnlyTheConfiguredCredential`, `EventStoreHttpPipeline_InProductionAuthorityMode_EnforcesEveryTokenValidationDimension`, generated Kestrel controllers and each shared handler matrix | PASS in tested fixtures. Generated REST returned 200 before the algorithm fix and 401 after it. A valid signed credential served as a positive control. Exhaustive deployed host and profile combinations remain NOT VERIFIED. |
| AD-10 and AD-36 | `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceSecurityExtensions.cs:77`, `src/Hexalith.EventStore/Authentication/JwtTrustedEffectDelegationVerifier.cs:117` | `WorkloadPrincipal_RejectsHumanGrants`, `InvalidCredential_IsDeniedBeforeDomainWork` and `JwtTrustedEffectDelegationVerifierTests` | PASS on EventStore source. Workload assertions reject human grants. The 7.6.0 ordinary workload evaluator strips those grants, so release conformance remains open. Resource validation uses a registered receiver. AD-28 remains separate. |
| OR23 | `../tenants/Directory.Build.targets:4`, `../tenants/src/Compatibility/EventStore76Authentication.cs:13` and `../tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsDomainJwtTests.cs:22` | `dotnet build Hexalith.Tenants.slnx -m:1 -c Release -p:UseHexalithProjectReferences=false -p:UseSharedCompilation=false` and the same command for `Hexalith.Tenants.Standalone.slnx` on Tenants main | PASS for package compilation and host checks. The initial CS1061 on API, UI and Sample is resolved. BLOCKED on release fingerprints and workload behavior. |
| G-AUTH-HOSTS and exact release evidence | `scripts/verify-jwt-hosts.py:92` and `src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtHosts.json:9` | `run-with-temp python3 -B scripts/verify-jwt-hosts.py artifacts/story-5-11-jwt/applications.log` and the same command with `--tenants ../tenants` | BLOCKED. Both exit 1. The pin contains the local API validator and lacks two registrations. The sibling passes discovery. No independent deployment pins were supplied for either run. |
| Approval and G-HIGH-RISK | [PRD §11.4](../../../prd-eventstore/prd-eventstore.md#L729) | `gh run list -R Hexalith/Hexalith.EventStore --branch main --limit 2` | NOT VERIFIED for the delivery commit. The current PRD retired G-HIGH-RISK on 2026-11-29. Use a reviewed PR and green CI on the exact commit. [Hosted main CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51848637485/job/160296001746) failed five AD-34 checks on `510a30402` before the local changes. |

## Local verification

The evidence directory contains `verified-sources.sha256` for 78 EventStore files, `tenants-verified.sha256` for the earlier 23 Tenants files, `package-compat/tenants-current.sha256` for the current 27 Tenants files and the startup reports. Commands ran under `run-with-temp` on .NET SDK 11.0.101. Each row describes a separate run. Some suites overlap.

| Evidence | Result |
| --- | --- |
| `release-combined-3.txt` | Both EventStore solutions built in Release with zero warnings and errors. The full Server suite reported 10,331 total, zero errors or failures, 25 skipped and one not run. The unchanged deadline test passed. |
| `release-tests.txt`, jobs 54, 55, 57–65 | Zero failures in the final runs. Admin Server Host 169, DomainService 2,083 including 9 skips, Operations 198, Sample 270, Admin UI 1,312, Admin Server 955 including 13 skips, Aspire JWT integration 12, ServiceDefaults 237, REST generators 358, MVC fixture 10, routing and Admin deadline checks 83. |
| `release-combined.txt` and `release-combined-2.txt` | AppHost 757/757 with approved 5.10 changes. Corrected Dapr prerequisites in negative startup tests. Admin UI, Sample and Operations then passed. The second run measured 6.65 seconds in `OwnerStopsWaitingForStalledStateWithinItsOwnDeadline` against a five-second limit. The targeted rerun passed unchanged. |
| `tenants-ui-5.txt`, `tenants-extra.txt` and `tenants-domain-1.txt` | Against EventStore source, 8,159 UI, 53 Sample, 130 API and domain, and 224 additional integration tests passed without skips. The standalone domain host returned HTTP 200 on `/alive`. Tenants builds emitted existing Aspire CS0618 warnings. |
| `local-release.txt` and `tenants-candidate.txt` | Packed 14 local EventStore packages. The first helper failed to locate the sibling checkout after packing. A separate consumer job verified all package hashes. The Tenants `ValidateCatalogSdkSelection` target rejected `7.6.1-local.511` as an unqualified SDK. No qualification checks changed. |

The gate needs a reviewed JSON map from `host/mode/scheme/profile` to the expected configuration hash through `--pins`. Do not derive expected configuration from the logs under test. Live release deployment, complete external sidecar and browser suites, and the final shipped dependency pair remain NOT VERIFIED.

## Package compatibility follow-up

The [package evidence directory](../../../../../artifacts/story-5-11-jwt/package-compat/) contains the commands, counts and source manifests. The Release, source and newer Tenants main jobs used identical final source files. The jobs used disposable workspaces with the declared Builds revisions. The unrelated Builds difference in the live Tenants checkout remains untouched.

| Evidence | Result |
| --- | --- |
| `release.txt`, `red-dedicated.txt`, `missing-workload-list.txt` | Reproduced the missing methods and the incorrect acceptance of a dedicated symmetric workload key without an explicit algorithm. The API also selected a configuration section too early for a late Production provider. |
| `checked-out-release.txt` and `release-verified.txt` | Release package build passed. Before the test-host diagnostic change all 8,161 UI, 136 selected integration and 55 Sample tests passed. The final rerun passed all 136 selected integration, 55 Sample and 10 UI JWT tests. |
| `latest-final.txt` | On Tenants `603d8d8edaffc9f2610ef0e87f39e8a3e7bf0e17` with Builds `b921aab637a151c3382f2b67dcb95bb10785ba3d`, the standalone Release solution built with six existing warnings. The final per-project checks passed all 136 selected integration, 55 Sample and 8,161 UI tests, zero skips. |
| `source-verified.txt` | EventStore source in Debug passed all 119 selected integration, 55 Sample and 10 UI JWT tests. Some builds reported existing Aspire CS0618 warnings. |
| `http-final.txt`, `dedicated-final.txt` and `gitlinks-final.txt` | Confirmed ServiceDefaults 7.6.0 in all four runtime manifests. Seven HTTP checks returned the expected 200 or 401. The domain host rejected missing dedicated algorithms before serving. No story-owned gitlink changed. |
| `sample-first-failures.txt`, `latest-early-failures.txt` | WebApplicationFactory sometimes saw a disposed provider after an expected startup refusal. The test now obtains the original exception from the same host when that happens. Tests still require startup failure, the correct cause and the existing redaction checks. |
| `discovery-final.txt`, `gate-reference.txt` and `gate-sibling.txt` | All eight discovery tests passed. The pinned Tenants release lacks the required registrations. The sibling passes discovery. The gate refuses both sets of unpinned reports. |

### EventStore main package checks

[Main run 51838677723](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51838677723/job/160264113601) failed five AD-34 checks on `f2f69bc2949f9355975e83d3a1e81d3d8dd31819`. That run used the catalog in Builds `b921aab637a151c3382f2b67dcb95bb10785ba3d`. The [next main run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51848637485/job/160296001746) on `510a3040238ab6792d803e52330dcdfe42d0cb1d` used Builds `62ebf2f5dee1d18e635d7d32b521728482bdb7f0` and failed the same five checks. The relevant package versions stayed the same. The maintainer approved only SignalR Redis 11.0.1, Azure.Core 1.65.1 and Azure.Security.KeyVault.Keys 4.11.0 in the exception register on 2026-12-25. Strict equality remains mandatory. The old local Builds version pins MSAL 4.92.0 and cannot pass the updated package and diagnostic checks. The disposable copies used the exact Builds revision from each main run. No change grants live Azure access, new credentials or production eligibility.

| Evidence | Result |
| --- | --- |
| `verify-catalog.txt` and `ad34.sha256` | All 13 direct package edges match main. The register changed only the three pins, decision text and date. The drift test rejects changes to all three approved versions. |
| `ad34-compatibility.txt` | All 12 SignalR wiring and options tests passed. Real MSBuild evaluation in Debug and Release gave 166 linked Gateway sources, 171 linked Server inputs and 38 linked bridge inputs. Corrected the conflicting Gateway counts. |
| `main-ad34.txt`, `main-verified.txt` | All 39 boundary tests passed, including the five hosted failures. The first full run reported 46 failures in local copies that lacked canonical dependency remotes and tags. The rerun with original remotes and release tags passed 1,935 tests and skipped the two probes that require packages. The probes passed separately below. |
| `package-consumers.txt` and `main-packages.sha256` | `dotnet pack Hexalith.EventStore.slnx -m:4 -c Release -p:UseHexalithProjectReferences=false -p:UseSharedCompilation=false -p:Version=7.6.1-local.511.1225 -p:PackageVersion=7.6.1-local.511.1225 -p:PackageOutputPath="$TMPDIR/feed"` produced 14 local archives. `python3 -B scripts/validate-nuget-packages.py "$TMPDIR/feed"` passed. Both package-only tests passed with `EVENTSTORE_PACKAGE_CONTRACT_DIR` set to the temporary feed. These disposable packages carry no release approval. |
| `pins-PayloadProtection.AzureKeyVault-failures.log`, `msal-format.txt` and `msal-red.txt` | Before the fix, the loopback test failed because the event-24 matcher recognized only the MSAL 4.92.0 header. The new tests reproduced the failure on 4.94.0. Both libraries put a request correlation ID immediately after a UTC timestamp. |
| `msal-verified.txt` and `msal-observation.txt` | On `510a30402` plus the local fixes, all 195 offline Azure adapter tests, 15 offline authority schema tests and 39 AD-34 checks passed with zero skips, including the five failures in [run 51848637485](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51848637485/job/160296001746). All three Release builds had zero warnings and errors. The real SDK made one request to the loopback 503 endpoint. The listener saw two permitted event-24 records and one permitted event-26 record with zero rejected records. |

The maintainer directed the MSAL compatibility fix on 2026-12-25. The [Story 8.6 disposition](../../../../implementation-artifacts/spec-8-6-identity-diagnostics-disposition.md) and its historical approval digest remain intact. The [AD-34 decision](../../../../../docs/architecture/dapr-infrastructure-exceptions.yaml) records the current SDK. `AzureIdentityDiagnosticPolicy.cs:48` excludes only the reviewed request correlation field after the full prohibited-value scan. `PinnedMsalEnvelopeNeverExemptsBodyIdentities` checks the previous and unreviewed versions, malformed timestamps, PII logging, unselected identifiers, and protected or configured identifiers in that field. The unit and live observers share this policy. No live Azure operations ran.

## Review

The BMAD developer skill ran medium review with three independent two-pass reviewers on the session model. No fallback or rejected findings. Review covered profiles, registration and configuration drift, discovery, host wiring, emitted fixtures and the Tenants source changes. The fixes require explicit HS256, preserve shared validation on named schemes, distinguish resource-capable receivers, check allowed callers, enforce the Tenants Sample policy and verify real startup paths. The current NFR3 explicit allowlist requirement supersedes the older implicit symmetric default. The release evidence gap remains open.

The package follow-up received a separate medium two-pass review on the session model. Both verified findings were fixed. The API now selects its section during options validation and the dedicated workload key requires its own explicit algorithm list. The 7.6.0 SDK still lacks versioned inventory and the updated workload rejection semantics. No review finding was rejected.

A separate medium two-pass review on the session model found no pin defects. The reviewer checked all 11 version bindings and 13 direct edges and identified the inconsistent Gateway counts. Both counts now match the evaluated project.

A fresh medium two-pass review of the MSAL change on the session model found no defects. It covered both observers, the event policy, SDK versions, the offline schema checks and the loopback test. No fallback or rejected findings.
