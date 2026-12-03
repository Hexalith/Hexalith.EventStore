---
title: 'Hide restricted Folders commands from connected agent discovery'
type: 'bugfix'
created: '2026-12-03'
status: 'in-progress'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: 'ba0258f81de242e5a77afad064ace371c57e36db'
context: ['{project-root}/docs/reference/development-route-catalog.md']
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Removing McpCli decorations from `ArchiveFolder` and `MutateFiles` stops submission through both heads, but public schema-v3 Gateway metadata still exposes them in connected discovery.

**Approach:** Reuse the authenticated surface and `UI-only` eligibility boundary at the producers. Keep the existing public HTTP routes available to authorized human callers, and deny restricted requests before any durable effect.

## Boundaries & Constraints

**Always:** Preserve wire identities, requests, legacy human transports, confidential UI admission, and existing tenant, permission, and domain checks. Use issuer-bound surface claims, never a caller's assertion of human intent. Verify on fresh isolated storage with a real Gateway, Folders receiver and both McpCli heads.

**Never:** Add a McpCli filter, mark the routes `internal`, assign `ui` to a public OAuth client, or substitute replay, HTTP acceptance, or a terminal double for live evidence. Do not publish, enroll, retire legacy tools, or mark Story 6.1 done in this work.

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/Controllers/RoutingCatalogMetadataController.cs` exports every public row. Reuse `src/Hexalith.EventStore.ServiceDefaults/Authentication/RouteCatalogSurfacePolicy.cs` to scope `UI-only` metadata to authenticated `ui`. Preserve non-UI-only metadata semantics, including conditional rows and generic unknown agent-eligible entries. `src/Hexalith.EventStore/Pipeline/RouteCatalogEligibilityBehavior.cs` already enforces submit eligibility on the held generation.
- Folders `src/Hexalith.Folders.Contracts/Routing/FoldersRuntimeCatalogDeclarations.cs` hardcodes eligibility. Mark exactly C01/C10 `public` and `UI-only`; keep the two declaration removals from `945f241e4dfa58637bcaf4350f133228d30ba7a4`.
- Folders `src/Hexalith.Folders.Server/FoldersDomainServiceEndpoints.cs` owns legacy archive and the shared legacy/native file mutation; `FileMutationAsync` may upload content before Gateway admission. Apply the same signed-surface boundary before that work and verify the legacy archive and native wrapper share the intended policy. `Authentication/FoldersGatewayHumanBearerHandler.cs` already preserves the original validated bearer.
- Extend `tests/Hexalith.EventStore.Server.Tests/Routing/RouteCatalogV3IngressTests.cs` and Folders `tests/Hexalith.Folders.Server.Tests/FoldersHumanCommandCatalogTests.cs` plus the endpoint regression tests. Reuse Folders `tests/Hexalith.Folders.AppHost.Tests/FolderDurabilityAcceptanceFixture.cs` and `WorkspaceContentDurabilityAcceptanceFixture.cs` for a fresh tenant and real Keycloak, Gateway, Folders, Dapr and persisted backing services. The existing EventStore `PrivateAuthenticationInfrastructure.cs` has separate issuer-signed surface examples.

## Tasks & Acceptance

- [x] Update Gateway metadata policy and HTTP tests. Keep normal generation, cache and response contracts. Verify both visible eligible rows and hidden restricted rows for an agent, authorized UI metadata, and refusal of missing or ambiguous surface claims.
- [x] Update Folders catalog eligibility and the earliest shared legacy/native mutation seam. Verify both commands still forward for authorized human bearers and that agent/service denials make no content or Gateway writes at those seams.
- [ ] In `run-with-temp`, build an exact-source candidate cohort without the unrelated dirty Folders and McpCli edits. Start the existing isolated Folders durability topology with the candidate Gateway and Folders artifacts. Bind both unmodified McpCli heads with candidate Folders Contracts and a signed `agent` profile to the live Gateway. Use the existing confidential human role in the isolated issuer for positive controls. Record actual components, startup/readiness, resolved dependencies, catalog root/generation and artifact identities.
- [ ] Save redacted before/after persisted state and request observations outside scratch. Record the full base revisions and exact candidate patch/artifact digests or commit IDs, commands, results, evidence links and any unresolved release blockers. Stop only the owned topology.

**Acceptance Criteria**

- Given the live committed schema-v3 catalog, when the connected CLI and MCP list or describe operations, then C01/C10 are absent and an eligible Folders operation is present as a positive control.
- Given the signed agent identity, when both heads try both restricted commands, then neither submits. When the Gateway and legacy/native boundaries independently authorize those operations, then restricted agent/service calls are refused with unchanged streams, write/admission state, and content/receipt state.
- Given an authorized human on the confidential surface, when using the supported legacy and confidential access paths with their existing payloads and policies, then archive and file mutation complete with their expected durable effects. Acceptance alone is insufficient.

## Implementation Notes

- Use exact, disposable candidate source graphs and preserve the sibling checkouts' unrelated edits. Evidence files can be retained in the workspace sibling `verification-folders-discovery-6-1` outside scratch.
- The existing durability fixture's `FolderDurabilityBootstrapConfiguration.Realm` adds `ui` to two test-only public clients. That setup is useful as a topology baseline, but not a confidential positive control. For this scenario use a dedicated confidential synthetic human client with issuer-bound `ui` and a distinct agent client.
- The pre-change Aspire baseline was initiated on Folders `21381765ae29b0b9c0e5b9d4562d96f099f9e6df` using its pinned repository graph. It retains a redacted `baseline-aspire.txt` in the verification directory.

## Spec Change Log

## Review Triage Log

## Design Notes

An isolated release-candidate run establishes this upstream fix only. Folders' published `2.5.0` helper cannot compose a source-free deployment, and the dependency graph and remaining Folders 5.13/5.14 requirements are separate Story 6.1 gates. The standalone Folders realm's public clients do not establish confidential UI identity. The isolated run must use an issuer-bound confidential human identity and say exactly what was exercised.

## Verification

- Focused Gateway and Folders catalog/admission checks through the repository's .NET 11 xUnit v3 lanes. Follow the Folders AppHost test README for the real, isolated durability lane.
- A deployment receipt must distinguish connected CLI/MCP evidence, server-side refusal and persisted-state comparison, and authorized human durable effects. Record any exact command and failure if stopped before that receipt exists.
- Gateway component verification on `ba0258f81de242e5a77afad064ace371c57e36db` plus the scoped controller and test changes used `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*RouteCatalogV3IngressTests' -showLiveOutput`. Build had zero warnings/errors and four tests passed with no skips. [Run log](../../../verification-folders-discovery-6-1/gateway-focused.txt).
- Folders focused verification on `21381765ae29b0b9c0e5b9d4562d96f099f9e6df` plus the scoped catalog, endpoint and fixture changes passed 337 tests across seven classes, with zero failures, errors or skips. [Run log and exact commands](../../../verification-folders-discovery-6-1/folders-focused-v3.txt).
