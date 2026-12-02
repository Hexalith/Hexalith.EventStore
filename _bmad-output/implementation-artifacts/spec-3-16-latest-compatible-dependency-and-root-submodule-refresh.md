---
title: 'Story 3.16 Latest-Compatible Dependency And Root Submodule Refresh'
type: 'chore'
created: '2026-12-02'
status: 'in-progress'
route: 'dispatch'
review_loop_iteration: 0
story_key: '3-16-latest-compatible-dependency-and-root-submodule-refresh'
baseline_commit: '349b35a61843b2b0ae4b39b38c696f4c106185ed'
context:
  - '{project-root}/_bmad-output/planning-artifacts/epics.md'
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-08-20.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The August audit predates the current catalog and root revisions.

**Approach:** Refresh Builds and in-scope gitlinks using exact upstream evidence, consumer proof and independent rollback groups.

**Decision (2026-12-02):** Evaluate all ten root declarations for update, including Platform, McpCli and CiCd. Apply only revisions that pass compatibility and existing ownership and exact-identity gates.

## Boundaries & Constraints

**Always:** Use only Builds for central versions. Preserve stable/intentional prerelease channels and align coupled families, including SDK exceptions. Apply PRD §8.4 and Story 3.17 policy. Retain infrastructure families lacking exact qualification or an approved path.

**Never:** Guess, downgrade, add provider exceptions or inline versions, weaken gates, touch unrelated work or rewrite Stories 3.11 and 3.13–3.15. Exclude nested submodules. No publication, deployment, commit, push or merge without separate authority.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Candidate selection | Listed stable or same-channel prerelease | Exercise the latest applicable candidate as a complete family | Retain only with exact failure or qualification gap, owner and recheck trigger |
| Incomplete feed | Unlisted, missing or unresolved registration/flat-container result | Record the original selection and source diagnostics | No inferred version or latest claim |
| Revision drift | Dirty checkout, moved upstream, or incompatible exact revision | Recheck fail-closed and isolate the affected group | Preserve unrelated bytes and rerun the affected checks |

</frozen-after-approval>

## Code Map

- `.gitmodules` and `evidence/story-3-16/preflight.txt` record ten clean checkouts at parent pins, nine differing upstream tips, and Builds already at upstream.
- `references/Hexalith.Builds/Props/Directory.Packages.props` and `Tools/{README.md,package-version-audit.json,package-version-exceptions.json}` own selections and audit history. The generator rejects uncommitted declarations.
- Local `evidence/story-3-16/live-audit.json` evaluates all 337 rows (158 families) at Builds `a22f775d9a96b6cf5e4f065bf8ed24106577ba99`. It identifies 22 newer stable candidates across 11 families; these are discoveries, not selections.
- `docs/concepts/dapr-infrastructure-boundary.md`, `docs/architecture/dapr-infrastructure-exceptions.yaml`, and the 3.17 backlog spec are current policy, register, and inventory handoff. No new runtime or deployment qualification belongs here.
- `Hexalith.EventStore.slnx` and FrontComposer, Tenants and Memories solutions define consumer lanes. FrontComposer's source graph includes Parties, absent from EventStore's root. Record that limitation without nested setup or package fallback. `tools/release-packages.json`, `scripts/ci-product-checks.py` and `tools/verify-release-api-compatibility.py` govern packaging.

## Tasks & Acceptance

**Execution**

- [x] `.gitmodules`, `nuget.config`, this spec — record SHA, status, history, remotes, catalog and UTC source preflight. Re-resolve upstream before application.
- [ ] Builds `Props/Directory.Packages.props` and `Tools/` — audit every row and test candidates and refusal cases by family. If selections change, leave a reviewable patch pending separate commit authority for final audit and Builds adoption.
- [ ] Consumer solutions and `tools/release-packages.json` — run both modes, evaluated graphs, individual tests, applicable generator/runtime/API checks and Release packing for AppHost, Server, Contracts, generators, Admin UI, FrontComposer, Tenants and Memories.
- [ ] Parent gitlinks, this spec, `sprint-status.yaml` — apply only verified reachable revisions and record before/after, exceptions, snapshots, commands/counts, blockers and named owner decisions. Require exact-SHA green CI and maintainer PR approval for done.

**Acceptance Criteria**

- Given registry discovery completes, when the audit is validated, then every row has both candidate channels, listing/source results, family, disposition, rollback, rationale, evidence and removal trigger, with no silent unknowns.
- Given a proposed package or gitlink change, when the applicable consumers and authority checks run, then selection requires both modes and exact identities; a failed change rolls back only its group and is rerun.
- Given completion is requested, when the handoff is inspected, then its pinned audit, owner decisions and exact-SHA CI agree without superseding unrelated authority or frozen packets.

## Implementation Notes

### Exact input and disposition

- EventStore baseline `349b35a61843b2b0ae4b39b38c696f4c106185ed`, Builds catalog authority `a22f775d9a96b6cf5e4f065bf8ed24106577ba99`, sole source `https://api.nuget.org/v3/index.json`. Both NuGet V3 registration and flat-container resources resolved. The 2026-12-01T23:54:46.5296127Z snapshot covers 337 listed rows and 158 rollback families. The raw committed catalog SHA-256 is `ebabf09b61aeba88135365b369788cb6610318f810fd3bebf1018cd675128497` and its normalized SHA-256 is `5daef192b73e9002a66bce90d801ece5ab47c193fb373cb7f3b30ca3a4603505`.
- `Tools/validate-package-version-audit.ps1` accepts both the checked-in Builds audit and the live snapshot. The local `evidence/story-3-16/` packet contains the complete 337-row audit (SHA-256 `4e20701e9269fa87af992224b8e2b716343feca3465fc1f0512407052b100ebe`), its per-source listing/diagnostics and both candidate channels, per-family disposable patches, raw preflight and re-resolved SHAs, evaluated dependency graphs, and command logs. It is local scratch under the repository evidence policy, not CI or release authority.
- A second registration pass at 2026-12-02T00:01:39Z found no later listed release in any of the four current prerelease channels. `CommunityToolkit.Aspire.Hosting.Dapr` `17.0.1-beta.1093` is cross-channel. Retain the audited `17.0.0-preview.1.261120-0454` pin. The Platform catalog validator requires that exact preview for the net11.0 pairing. PRD §8.4 and Story 3.17 do not grant runtime qualification or an exception. Recheck with the Builds and Platform maintainers when a newer same-channel package has exact AppHost and qualified profile evidence, or when they approve and prove a channel change.
- No shared package version, tool or SDK pin, infrastructure family, architecture stack row, release workflow, or frozen packet changed. The unsigned candidate diffs are independent experiments in `evidence/story-3-16/`, not selections. Any later selected catalog diff must be reviewed by Builds, committed separately with authority and validated by regenerating the revision-bound audit before EventStore adopts it. The generator does not accept a dirty declaration.

### Package candidates retained pending evidence

The 22 newer stable rows form the following rollback groups. A probe that resolves a candidate with the central catalog is download/compile evidence only. A consumer's package-mode pass is not its source-mode pass. Owners below are accountable maintainers, not approvals already obtained.

| Family | Rows | Before → candidate | Owner and recheck trigger |
| --- | ---: | --- | --- |
| `hexalith-conversations` | 3 | 2.2.3 → 2.3.0 | Builds + Conversations. The family resolves in both probe modes. Conversations is not root-declared, and the pinned Projects compatibility cohort has a separate Conversations selection. Recheck against the owning release and Projects family proof. |
| `hexalith-folders` | 6 | 2.3.2 → 2.4.0 | Builds + Folders. All six packages resolve together in both probe modes. The Folders deployment/source consumer is absent from the root workspace. Recheck with the owner's source and package mode proof for the complete new family and its EventStore SDK cohort. |
| `hexalith-mcpcli` | 1 | 5.0.2 → 5.0.3 | Builds + McpCli. Tenants.Contracts.Tests builds with the candidate in both modes, but its full runs timed out (exit 124). The catalog row alone does not establish exact coordination with `Hexalith.McpCli` under the Builds Story 15 pair gate. Recheck with signed pair identity, supported Tenants consumer evidence and an aligned McpCli AppHost SDK. |
| `hexalith-tenants` | 5 | 8.1.2 → 8.1.3 | Builds + Tenants + Platform. The five packages resolve together. The Builds release-owner gate and Platform's approved 8.1.2 intake are not 8.1.3 acceptance. Recheck with the Tenants owner contract for the complete new family, Platform intake and EventStore consumer evidence. |
| `hexalith-works` | 1 | 2.0.1 → 2.1.0 | Builds + Works. Both mode probes restore the candidate. Works is not root-declared. Recheck on the owner solution in both modes with the compatibility wrapper and actual consumers. |
| `package:githubactionstestlogger` | 1 | 3.0.5 → 3.0.6 | Builds. Both probes pass. The evaluated solution graphs contain no direct consumer. Recheck a real reporter's CI result output/discovery and provenance on the owning checkout. |
| `package:hotchocolate` | 1 | 16.7.7 → 16.7.8 | Builds + GraphQL consumer maintainer. Both probes pass. No evaluated direct consumer establishes schema generation or runtime behavior. Recheck on the owning GraphQL runtime and its resolved transitive family. |
| `package:jsonschema.net` | 1 | 9.7.0 → 9.7.1 | Builds + EventStore. EventStore.Testing runs 344 tests successfully in each mode. Builds.Tooling.IntegrationTests compiles and runs, with one offline test passing and 12 existing G-4 live tests skipped per mode. Recheck real tooling/schema execution and release API/package compatibility on the exact committed candidate catalog. |
| `package:microsoft.identity.client` | 1 | 4.92.0 → 4.93.0 | Builds + identity consumer maintainer. Both probes pass. No direct reference in the evaluated solution graphs supplies authentication or transitive-provider proof. Recheck the owning authentication path without granting a provider exception. |
| `package:microsoft.playwright` | 1 | 1.65.1 → 1.65.2 | Builds + EventStore. Candidate Admin.UI E2E compiles and runs against its private Chromium install in both modes (50 passed and the same two declared DW5 dialog accessibility skips per mode). `microsoft-playwright.patch` is ready for Builds owner review, not a catalog selection. Recheck the two unproved accessibility cases and the committed-catalog audit before adoption. |
| `package:radzen.blazor` | 1 | 13.4.0 → 13.4.1 | Builds + UI consumer maintainer. Both probes pass. Recheck an actual owning render/accessibility lane and evaluated graph. A package probe cannot establish UI compatibility. |

### Root revisions and rollback

The candidate column comes from direct `git ls-remote --exit-code <.gitmodules URL> refs/heads/main` on all ten declarations. The nine differing revisions are fast-forwards. Each applied group was independently re-resolved immediately before switching its clean root checkout to the verified commit. No nested submodule was initialized or updated. The three gitlinks were subsequently recorded outside this build in EventStore commit `9766b7801e2dddf8736ce240fb084fb15e5cf5ae`. For an authorized rollback, isolate the affected gitlink and rerun that row's validation on the recorded before revision. Do not rewrite the recorded parent commit.

| Root repository | Parent before | Upstream candidate | Worktree disposition and evidence |
| --- | --- | --- | --- |
| Hexalith.AI.Tools | `cf31b84df92786c37593b6d3d31a27cde1366cf7` | `99fcfc60d8accf95d005fe4f22443b95442073f3` | Advanced. The changed upstream paths are CI-owned files and the nested Builds declaration only. Domain authoring guardrails pass 37/37 in each mode. [Exact CI](https://github.com/Hexalith/Hexalith.AI.Tools/actions/runs/46742491241). |
| Hexalith.Builds | `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` | `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` | Retained, already equal. Story 3.21's frozen v6.12.2 checker separately rejects the pre-existing parent baseline, which already points at this SHA. Builds and EventStore maintainers must reconcile the conflicting exact-identity authority before a new catalog can be adopted. [Exact CI](https://github.com/Hexalith/Hexalith.Builds/actions/runs/46679024042). |
| Hexalith.CiCd | `6bd0997180fafdca500c88825fad209ca03440ad` | `0a57e336a36db0fc6c51d7681add07286ba83b83` | Retained. Candidate changes the delivery/catalog authority for other modules and has green [Evidence](https://github.com/Hexalith/Hexalith.CiCd/actions/runs/46763272295) and [Delivery](https://github.com/Hexalith/Hexalith.CiCd/actions/runs/46763272352). EventStore's exact Builds pin check still fails, and this work does not adopt a new delivery policy. Recheck against the EventStore and CiCd owners' delivery and frozen-packet decisions. |
| Hexalith.Commons | `15c616edc7b0a3f7d4360fff3456f6e92445a081` | `725a5c921833f555497c887b31f68d88c015350e` | Advanced. The diff is limited to CI-owned files and the nested Builds declaration. EventStore.Client graph and build pass in each mode, with 2,504 tests passing and two existing Dapr live-test opt-in skips per mode. [Exact CI](https://github.com/Hexalith/Hexalith.Commons/actions/runs/46742663283). |
| Hexalith.FrontComposer | `51e91eb68ecb33d44d1bdc6d37f4596f8395205b` | `87bb575c17cadffd3ca34fcf833bb79371ee4420` | Retained. The candidate activates the owner's dependency seal. The EventStore workspace cannot evaluate the full FrontComposer source graph, including the absent Parties checkout. Recheck the exact sealed tuple on the owning workspace. [Upstream CI](https://github.com/Hexalith/Hexalith.FrontComposer/actions/runs/46742848617). |
| Hexalith.McpCli | `07b52cd0e66efe83a56b1fdeec802927a7136e05` | `15f20010cd8ee71a21cdcfbe883507ab82efdfb0` | Retained. Baseline non-CPM AppHost SDK `13.6.4` is not aligned with Aspire `17.0.0`. Recheck with McpCli's exact green CI, product and tool authority, and aligned exception inventory. [Candidate CI](https://github.com/Hexalith/Hexalith.McpCli/actions/runs/46774077205). |
| Hexalith.Memories | `782660b4ffbeda110551ac7e8847928be948e4e0` | `ee38ddb6f3514a8ba44eca1f0aef0c37f7510daf` | Retained. Candidate changes migration/store recovery semantics, the package authority validator rejects pre-existing consumer overrides, and exact [CI was cancelled](https://github.com/Hexalith/Hexalith.Memories/actions/runs/46771886272). Recheck with Memories source/package and exact recovery proof. |
| Hexalith.Platform | `594beee5a7e634a88c82f83f98a0e410c94099a5` | `fd6af52670c7f5aa17d4a4fcff4cd5b345d59bab` | Retained. Candidate changes the qualified Platform composition, Catalog Builder and Agents caller-authority lanes. A tip is not a replacement for the existing runtime or support identity. Recheck with the Platform owner on a qualified exact tuple and [candidate preflight](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46774074310). |
| Hexalith.PolymorphicSerializations | `225b7ddfea73b69be5f168c58544d615f20b3776` | `c200a6fe9d5b93aec927977959c05c59fd621661` | Advanced. The diff is limited to CI-owned files and the nested Builds declaration. The serialization consumer graph evaluates and 15/15 tests pass in each mode. [Exact CI](https://github.com/Hexalith/Hexalith.PolymorphicSerializations/actions/runs/46743204195). |
| Hexalith.Tenants | `e45bffccef3e8d3471cd668025641b33fa20063b` | `4af7ef375fa7faa529d8f3d74cee10ddd97a759b` | Retained. The tip is documentation-only, but exact [Story Guards failed](https://github.com/Hexalith/Hexalith.Tenants/actions/runs/46757743893). Recheck after the Tenants owner clears or explicitly resolves the failed gate. |

The earlier preflight differs from the direct re-resolution for several upstream tips. The exact candidates above were independently reconciled against the parent pins. No PR approval from either the Builds or EventStore maintainer is recorded. Both the story and sprint tracker remain `in-progress`.

## Spec Change Log

- 2026-12-02 — Recorded the live catalog snapshot, candidate dispositions and independent root revision checks. Frozen intent and prior story packets unchanged.

## Review Triage Log

## Verification

- Run Builds `Tools/validate-{central-package-versions,platform-version-catalog,dapr-package-versions,package-version-exceptions,package-version-audit,consumer-package-authority}.ps1`, `Tools/test-authoritative-package-catalog.ps1` and `Tools/test-package-version-audit-{generator,validator}.ps1` with documented inputs.
- Under `run-with-temp`, restore/build `.slnx` with `-warnaserror` and transitive NuGet audit for `Configuration/UseHexalithProjectReferences` pairs `Debug/true` and `Release/false`. Run built test assemblies individually, manifest pack/API verification and `git diff --check`.

### Results

- Builds: central validation passed 337 rows, Dapr validated eight SDK rows at 1.19.1, the Platform catalog validated its exact 17.0.0 preview integration, and the exception inventory schema validated 17 entries. The authoritative test passed 70 identities, seven shared versions, two Memories selections and five canonical families. The audit validator passed 337 rows/158 families against each of the pinned and live audit inputs. The dirty-catalog negative control returned 1 and did not generate an audit. The EventStore consumer-authority validator passed 74 projects. The Tenants, Memories and FrontComposer validators failed against existing module version overrides/fixture declarations. The EventStore-wide exception scan is not the documented ChatBot umbrella profile and reported 24 gaps, including the McpCli AppHost mismatch, EventStore Admin CLI and FrontComposer Stryker pin drift, and missing non-root owners. No exclusions or exception edits were used to turn these into passes.
- EventStore: the baseline and combined applied-root `.slnx` generation, restore and build passed in both modes. Within each mode, the before/after evaluated package and project edge snapshots are byte-identical (Debug SHA-256 `8ae67fa424e7feb24792cd2bb23d114cf69566c497e9666d53e597ae930f2246`, Release `1911912a52d0939eab7ab9407f500359cbff31aa36fc4340b38b5aebc1d697c9`). Baseline Contracts dependency-mode 25/25, generator 322/322 and Admin.UI 1,143/1,143 passed in each mode. The full baseline AppHost and Server built assemblies timed out at 140 seconds (124) in both modes.
- Tenants and Memories evaluated, restored and built both modes on the retained pins. The Debug source builds passed on isolated reruns after initial parallel builds shared EventStore outputs and encountered MSB3026. Tenants.Sample passed 45/45 and Memories.AccessTelemetry 266/266 in each mode. FrontComposer Release/package restored and built, and Contracts.UI passed 10/10. The full CLI suite attempt timed out. FrontComposer Debug/source failed graph generation and restore with MSB3202 for absent source checkouts, including Parties. No nested setup or source-mode package fallback was used.
- Builds `pwsh -NoProfile -File Tools/test-package-version-audit-validator.ps1` passed 109 scenarios. `pwsh -NoProfile -File Tools/test-package-version-audit-generator.ps1` failed once on the missing shim-readiness handshake and on retry on the staged-declaration refusal fixture. The separate dirty-catalog negative passed. Do not treat either result as a passing generator suite.
- Applied-root test receipts are `evidence/story-3-16/final-applied-{Debug,Release}-eventstore.log` and `focused-final-{Debug,Release}.log` in the same local directory. Each mode passed Contracts dependency evaluation 25/25, generator 322/322, Admin.UI 1,143/1,143, focused AppHost topology 8/8 and focused Server health 8/8. Both full Server and AppHost assemblies exceeded the initial 140-second local cap.
- Unchanged-baseline diagnostic at `349b35a61843b2b0ae4b39b38c696f4c106185ed`: Debug/source Server.Tests build passed. Its built `net11.0` assembly with `-method Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets -method Hexalith.EventStore.Server.Tests.Routing.PublishedTenantQuerySelectorAbiTests.AuthenticPublicTenantSevenConstructsOriginalDeclarationsAgainstExtendedContracts` ran 2 tests, failed both and exited 1. The first reports 16 tracked-content matches in pre-existing fixture inputs. The second stops at the frozen archive hash comparison, before ABI validation. Both signatures also occur in the Tenants candidate, so neither is evidence of a candidate-specific regression. No fixture or expectation changed. See `evidence/story-3-16/repro-baseline-server.log`.
- Serialized Release/package AppHost retry on `9766b7801e2dddf8736ce240fb084fb15e5cf5ae`: `timeout --kill-after=30s 600s dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Release/net11.0/Hexalith.EventStore.AppHost.Tests.dll` passed 417/417, zero skips, in 550.397 seconds. The initial local cap was shorter than the suite's normal run in this environment. See `evidence/story-3-16/retry-final-Release-apphost.log`.
- Serialized Debug/source AppHost retry on the same commit, with the corresponding Debug assembly and 600-second cap, ran all 417 tests in 557.493 seconds. It had 416 passed, one failed and zero skips. The selected-sample owner child build did not inherit the parent's source-mode command-line MSBuild property, so the exact SDK-byte guard rejected its Contracts assembly. A fresh Debug/source build and isolated `-method Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentRouteCatalogOwnerPreparationTests.ActualSelectedSampleLoadsItsCompleteExistingOwnerInventoryAsync` run with `UseHexalithProjectReferences=true` exported to the child process passed 1/1 at the same commit. This does not claim a green full Debug run. See `evidence/story-3-16/retry-final-Debug-apphost.log` and `retry-final-Debug-apphost-source-env.log`.
- Applied-root Release commands passed `python3 scripts/pack-release-packages.py "$TMPDIR/packages" 999.0.0-ci-test`, `python3 scripts/validate-nuget-packages.py "$TMPDIR/packages"`, `python3 scripts/validate-consumer-package-references.py "$TMPDIR/packages"`, and `python3 tools/verify-release-api-compatibility.py "$TMPDIR/packages" 999.0.0-ci-test --work-directory "$TMPDIR/api-evidence"`. The fixtures validated 14/14 private packages, 13 package-only consumers plus one tool consumer, and all 14 API families with compatible, removed-member and renamed-parameter controls. No package was published.
- [Exact EventStore CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46777284041) for `9766b7801e2dddf8736ce240fb084fb15e5cf5ae` cannot pass. The [Contracts job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46777284041/job/143106123997) reported 1,772 passed, one failed and two skipped. `PackageOwnershipGovernanceTests.TenantsSourceGitlinkMatchesItsStablePackageReleaseLine` expected catalog `v8.1.2`, while `git -C references/Hexalith.Tenants describe --first-parent --tags --abbrev=0 --match v8.1.2 --match v8.1.3 e45bffccef3e8d3471cd668025641b33fa20063b` returns `v8.1.3`. Both gitlinks and the test source blob are identical at the pre-refresh baseline and the applied-root commit. The coordinated Tenants/Builds release line cannot be repaired by any of the three applied gitlinks. No guard was weakened and no maintainer approval is recorded.
